using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// The next card of today's session, as an exercise without its answer and with a fresh <c>ClientEventId</c> (Guid v7). The order is that of <see cref="SessionOrder.Plan"/>: overdue, due, problem words, then new
/// words up to what is left of the person's daily limit. A new word has no card row yet; its card is made by its first review. A word whose answer cannot be hidden in an exercise is left out. The choices of a card are the same on every call until it is answered.
/// As a tool the answer of this service holds no Indonesian text at all (the choices are left out of the JSON, see <see cref="LearnCard"/>): the model never sees the solution.
/// </summary>
[Tool(Main = true)]
public sealed class NextCard(Zones zones, TimeProvider clock) : Service<None, NextCardResult>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    /// <summary>A number made only from the three values (FNV-1a over their bytes), the same on every machine and every start (<c>string.GetHashCode</c> is not).</summary>
    internal static int Seed(Guid person, Guid word, int reps)
    {
        var hash = 2166136261u;
        Span<byte> bytes = stackalloc byte[36];
        person.TryWriteBytes(bytes[..16]);
        word.TryWriteBytes(bytes[16..32]);
        BitConverter.TryWriteBytes(bytes[32..], reps);
        foreach (var b in bytes) hash = (hash ^ b) * 16777619u;
        return (int)hash;
    }

    protected override async ValueTask<Result<NextCardResult>> Run(Call<None> c)
    {
        var now = clock.GetUtcNow();
        var dayStart = LearnDay.Start(now, zones.For(c.Caller));      // the day of the person's own clock
        var batch = c.Sql.Batch();
        var settings = batch.Add("select new_per_day from learner_settings where user_id = $1", r => r.GetInt32(0), c.UserId);
        var started = batch.Add(TodaySql.NewToday, r => r.GetInt32(0), c.UserId, dayStart);
        // the cards that are due now or are problem words, with their (published) word in the same row
        var cards = batch.Add("select c.id, c.word, c.difficulty, c.stability, c.due_at, c.reps, c.lapses, c.last_review_at, " + LearnSql.WordColumns
            + " from cards c join words w on w.id = c.word where c.user_id = $1 and c.skill = 'write' and w.status = 'published' and (c.due_at <= $2 or c.lapses >= $3)",
            r => (Card: ReviewWrite.Map(r), Word: LearnSql.Word(r, 8)), c.UserId, now, SessionOrder.LeechLapses);
        var fresh = batch.Add(LearnSql.Unseen, r => LearnSql.Word(r), c.UserId, LearnSql.UnseenScan);
        await batch.RunAsync(c.Ct);

        var limit = Math.Max(0, (settings.Items.Count == 1 ? settings.Items[0] : LearnerSettings.DefaultNewPerDay) - started.Items[0]);
        // a word that cannot be asked (its answer stands in its prompt) takes no place, new or due
        var usableCards = cards.Items.Where(x => ExerciseMaker.IsUsable(x.Word)).ToList();
        var newWords = LearnSql.Usable(fresh.Items);
        var words = usableCards.ToDictionary(x => x.Word.Id, x => x.Word);
        foreach (var w in newWords) words[w.Id] = w;
        var all = usableCards.Select(x => new SessionCard(x.Card.Word.ToString(), ReviewWrite.StateOf(x.Card, now), x.Card.Lapses >= SessionOrder.LeechLapses))
            .Concat(newWords.Select(w => new SessionCard(w.Id.ToString(), CardState.New(now))));
        var plan = SessionOrder.Plan(all, now, dayStart, limit);
        // every word of the plan can be asked (unusable ones were left out above), so the first card of the plan is the next card: two trips in all (the batch, the pool of the word)
        if (plan.Count > 0)
        {
            var next = plan[0];
            var word = words[Guid.Parse(next.Id)];
            var pool = await c.Sql.QueryAsync(LearnSql.Pool, LearnSql.Word, c.Ct, word.Id, word.Topic, word.PartOfSpeech);
            // the same card shows the same choices when the page is loaded again (a reload must not tell the right one): the draw is seeded by person, word and reps
            if (ExerciseMaker.For(word, next.State, pool, new Random(Seed(c.UserId, word.Id, next.State.Reps))) is { } exercise)
            {
                var task = exercise.Task;
                return new NextCardResult(false, new LearnCard(word.Id, next.State.IsNew, task.VisiblePrompt, task.Mode, [.. task.Options.Select(o => o.Text)], Guid.CreateVersion7()), plan.Count);
            }
        }
        return new NextCardResult(true, null, 0);
    }
}
