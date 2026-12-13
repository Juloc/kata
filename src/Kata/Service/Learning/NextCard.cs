using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// The next card of today's session, as an exercise without its answer and with a fresh <c>ClientEventId</c> (Guid v7). The order is that of <see cref="SessionOrder.Plan"/>: overdue, due, problem words, then new
/// words up to what is left of the person's daily limit. A new word has no card row yet; its card is made by its first review. A word whose answer cannot be hidden in an exercise is left out.
/// </summary>
[NoTool("a session of learning is run by the pages of the app")]
public sealed class NextCard(Zones zones) : Service<None, NextCardResult>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    /// <summary>How many cards of the plan are tried for an exercise before the session says it is done.</summary>
    private const int Tries = 10;

    protected override async ValueTask<Result<NextCardResult>> Run(Call<None> c)
    {
        var now = DateTimeOffset.UtcNow;
        var dayStart = LearnDay.Start(now, zones.For(c.Caller));      // the day of the person's own clock
        var batch = c.Sql.Batch();
        var settings = batch.Add("select new_per_day from learner_settings where user_id = $1", r => r.GetInt32(0), c.UserId);
        var started = batch.Add(TodaySql.NewToday, r => r.GetInt32(0), c.UserId, dayStart);
        var cards = batch.Add("select id, word, difficulty, stability, due_at, reps, lapses, last_review_at from cards where user_id = $1 and skill = 'write' and (due_at <= $2 or lapses >= $3)", ReviewWrite.Map, c.UserId, now, SessionOrder.LeechLapses);
        var fresh = batch.Add(TodaySql.UnseenWords, r => r.GetGuid(0), c.UserId, LearnerSettings.MaxNewPerDay);
        await batch.RunAsync(c.Ct);

        var limit = Math.Max(0, (settings.Items.Count == 1 ? settings.Items[0] : LearnerSettings.DefaultNewPerDay) - started.Items[0]);
        var all = cards.Items.Select(x => new SessionCard(x.Word.ToString(), ReviewWrite.StateOf(x, now), x.Lapses >= SessionOrder.LeechLapses))
            .Concat(fresh.Items.Select(id => new SessionCard(id.ToString(), CardState.New(now))));
        var plan = SessionOrder.Plan(all, now, dayStart, limit);
        var rnd = Random.Shared;
        foreach (var next in plan.Take(Tries))
        {
            var id = Guid.Parse(next.Id);
            var word = (await c.Sql.QueryAsync(LearnSql.OneWord, LearnSql.Word, c.Ct, id)).FirstOrDefault();
            if (word is null) continue;
            var pool = await c.Sql.QueryAsync(LearnSql.Pool, LearnSql.Word, c.Ct, word.Id, word.Topic, word.PartOfSpeech);
            if (ExerciseMaker.For(word, next.State, pool, rnd) is not { } exercise) continue;
            var task = exercise.Task;
            return new NextCardResult(false, new LearnCard(word.Id, next.State.IsNew, task.VisiblePrompt, task.Mode, [.. task.Options.Select(o => o.Text)], Guid.CreateVersion7()), plan.Count);
        }
        return new NextCardResult(true, null, 0);
    }
}
