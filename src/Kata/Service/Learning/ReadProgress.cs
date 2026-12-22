using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// The progress of the person, and of nobody else (DATA-03): at most two trips. The rules of the numbers:
/// <list type="bullet">
/// <item>Words learnt: the words whose card is now in the state "review" (its last review left it a stability of 3 days or more). A word answered wrong afterwards is back in "learning" and does not count.</item>
/// <item>Remembered: the mean of <see cref="Fsrs.Retrievability"/> now over all cards of the person; none without cards.</item>
/// <item>Minutes per day: the answer time of the last 28 days (today and the 27 days before it, in the person's time zone), per day and their mean over all 28, so days without learning count too.</item>
/// <item>Strength: every published word by <see cref="ExerciseMaker.StrengthOf"/>, the mark <c>list_words</c> shows. "Problem" there (many lapses) is another thing than the problem words below.</item>
/// <item>Due: the cards due on each of the next <see cref="DueDays"/> days of the person's zone; overdue ones and those of later today count for today. New words are not cards yet.</item>
/// <item>Problem words: at least <see cref="MinWrong"/> wrong answers in those 28 days, at most <see cref="MaxProblems"/>, the most wrong first, then the latest.
/// Confused with: a wrong answer given at least twice for the word (in those days) that is an accepted answer of another word.</item>
/// </list>
/// An answer that was taken back counts nowhere: <see cref="UndoReview"/> removes its review and puts the card back. Words that are no longer published count nowhere.
/// </summary>
[Tool(Main = true)]
public sealed class ReadProgress(Zones zones, TimeProvider clock) : Service<None, ProgressNumbers>
{
    public const int Days = 28, MinWrong = 3, MaxProblems = 20, MinSameAnswer = 2, DueDays = 7;

    public override ServiceInfo Info => new(Op.Read, "words.read");

    private const string Cards = """
        select c.state, c.stability, c.last_review_at, c.reps, c.lapses, c.due_at from cards c join words w on w.id = c.word and w.status = 'published'
        where c.user_id = $1 and c.skill = 'write'
        """;

    private const string Published = "select count(*)::int from words where status = 'published'";

    // $1 person, $2 start of the window, $3 the person's zone; one row per day with an answer
    private const string Time = """
        select (reviewed_at at time zone $3)::date, sum(ms)::bigint from reviews
        where user_id = $1 and reviewed_at >= $2
        group by 1
        """;

    // $1 person, $2 start of the window, $3 the fewest wrong answers, $4 the most words; one row per problem word and text that was answered
    private const string Wrong = """
        with wrong as (
          select c.word, r.given_answer, r.reviewed_at from reviews r
          join cards c on c.id = r.card and c.user_id = $1 and c.skill = 'write'
          join words w on w.id = c.word and w.status = 'published'
          where r.user_id = $1 and r.reviewed_at >= $2 and not r.correct),
        top as (
          select word, count(*)::int as times, max(reviewed_at) as last from wrong group by word having count(*) >= $3
          order by times desc, last desc, word limit $4)
        select t.word, w.indonesian, w.german, t.times, t.last, g.given_answer, count(*)::int, max(g.reviewed_at)
        from top t join words w on w.id = t.word join wrong g on g.word = t.word
        group by t.word, w.indonesian, w.german, t.times, t.last, g.given_answer
        order by t.times desc, t.last desc, t.word
        """;

    // $1 answers without their spaces (as the answer check also compares them); the answers are content of the app and belong to nobody
    private const string Meant = """
        select replace(a.normalized, ' ', ''), w.id, w.indonesian, w.german from word_answers a join words w on w.id = a.word and w.status = 'published'
        where replace(a.normalized, ' ', '') = any($1)
        order by w.external_id
        """;

    private sealed record WrongRow(Guid Word, string Indonesian, string German, int Times, DateTimeOffset Last, string Given, int Same, DateTimeOffset SameLast);

    protected override async ValueTask<Result<ProgressNumbers>> Run(Call<None> c)
    {
        var now = clock.GetUtcNow();
        var zone = zones.For(c.Caller);
        var from = LearnDay.Start(now, zone, Days - 1);
        var batch = c.Sql.Batch();
        var cards = batch.Add(Cards, r => (State: r.GetString(0), Stability: r.GetDouble(1), Last: r.IsDBNull(2) ? (DateTimeOffset?)null : r.GetFieldValue<DateTimeOffset>(2),
            Reps: r.GetInt32(3), Lapses: r.GetInt32(4), Due: r.GetFieldValue<DateTimeOffset>(5)), c.UserId);
        var published = batch.Add(Published, r => r.GetInt32(0));
        var time = batch.Add(Time, r => (Day: r.GetFieldValue<DateOnly>(0), Ms: r.GetInt64(1)), c.UserId, from, zone.Id);
        var wrong = batch.Add(Wrong, r => new WrongRow(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetFieldValue<DateTimeOffset>(4), r.GetString(5), r.GetInt32(6), r.GetFieldValue<DateTimeOffset>(7)),
            c.UserId, from, MinWrong, MaxProblems);
        await batch.RunAsync(c.Ct);

        double? remembered = cards.Items.Count == 0 ? null
            : Math.Round(cards.Items.Average(x => Fsrs.Retrievability(new CardState(x.Stability, 0, now, 0, 0, x.Last), now)), 3);

        // per problem word (in the order of the statement) the wrong answers that came more than once, the most frequent and latest first; spellings the answer check takes as one are one
        var words = wrong.Items.GroupBy(x => x.Word).Select(g => (Word: g.First(), Repeated: g
            .GroupBy(x => AnswerCheck.Normalize(x.Given).Replace(" ", "", StringComparison.Ordinal))
            .Where(a => a.Key.Length > 0 && a.Sum(x => x.Same) >= MinSameAnswer)
            .OrderByDescending(a => a.Sum(x => x.Same)).ThenByDescending(a => a.Max(x => x.SameLast))
            .Select(a => a.Key).ToList())).ToList();
        var asked = words.SelectMany(w => w.Repeated).Distinct().ToArray();
        var meant = asked.Length == 0 ? [] : await c.Sql.QueryAsync(Meant, r => (Answer: r.GetString(0), Word: new ConfusedWord(r.GetGuid(1), r.GetString(2), r.GetString(3))), c.Ct, [asked]);

        var problems = words.Select(w => new ProblemWord(w.Word.Word, w.Word.Indonesian, w.Word.German, w.Word.Times,
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(w.Word.Last, zone).Date),
            w.Repeated.Select(a => meant.FirstOrDefault(m => m.Answer == a && m.Word.WordId != w.Word.Word).Word).FirstOrDefault(x => x is not null))).ToList();

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).Date);
        var msByDay = time.Items.ToDictionary(x => x.Day, x => x.Ms);
        var minutes = Enumerable.Range(0, Days).Select(i => Math.Round(msByDay.GetValueOrDefault(today.AddDays(i - Days + 1)) / 60000d, 1)).ToList();

        var marks = cards.Items.Select(x => ExerciseMaker.StrengthOf(x.Reps, x.Stability, x.Lapses)).ToList();
        int Marked(string mark) => marks.Count(m => m == mark);
        var (strong, learning, problem) = (Marked("strong"), Marked("learning"), Marked("problem"));
        var strength = new StrengthCounts(strong, learning, problem, published.Items[0] - strong - learning - problem);

        // the end of day i is the start of the day after it
        var ends = Enumerable.Range(0, DueDays).Select(i => LearnDay.Start(now, zone, -(i + 1))).ToList();
        var due = ends.Select((end, i) => cards.Items.Count(x => x.Due < end && (i == 0 || x.Due >= ends[i - 1]))).ToList();

        return new ProgressNumbers(cards.Items.Count(x => x.State == "review"), remembered,
            Math.Round(msByDay.Values.Sum() / 60000d / Days, 1), msByDay.Count, problems, minutes, strength, due);
    }
}
