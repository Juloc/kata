using System.Globalization;
using Base.Core;
using Base.Ui;
using Kata.Learning;

namespace Kata.Progress;

/// <summary>
/// Fortschritt (/progress): wide, the three figures, the minutes of the last 28 days and the problem words beside the person's words by strength and what is due next; on a phone the same in one column in that order.
/// Every number comes from <see cref="ReadProgress"/>, the daily goal from <see cref="ReadLearnerSettings"/>; the page only arranges them. Base parts only (<see cref="NumberStrip"/>, <see cref="Chart"/>, <see cref="Table{TRow}"/>,
/// <see cref="MainSide"/>), so it works without script. Without any answer it shows the empty state with the way to /learn.
/// </summary>
// 4 trips: the session, the progress in one batch, the words the wrong answers meant, and the goal
[Page("/progress", "words.read")]
[Budget(Trips = 4)]
public sealed class ProgressPage(ReadProgress read, ReadLearnerSettings settings) : Page
{
    private ProgressNumbers _n = new(0, null, 0, 0, [], [], new(0, 0, 0, 0), []);
    private int _goal = LearnerSettings.DefaultGoalMinutes;
    private bool _mayLearn, _answered;

    public override async ValueTask Load(PageContext c)
    {
        var progress = await c.Run(read, default);
        if (!progress.Ok) { c.Fail(progress.Error!); return; }
        _n = progress.Value;
        _mayLearn = c.Allows("learn.write");
        // a card is what an answer leaves behind, so without cards and without a day with an answer nothing was ever answered
        _answered = _n.Remembered is not null || _n.DaysLearnt > 0;
        if (!_answered) return;
        var own = await c.Run(settings, default);
        if (!own.Ok) { c.Fail(own.Error!); return; }
        _goal = own.Value.GoalMinutes;
    }

    public override void Define(PageBody page)
    {
        page.Title("nav.progress");
        if (!_answered)
        {
            page.Add(_mayLearn
                ? new EmptyState(Ic.Activity, "progress.empty.title", "progress.empty.text", "/learn", "today.start", "play")
                : new EmptyState(Ic.Activity, "progress.empty.title", "progress.empty.text"));
            return;
        }
        if (_mayLearn && _n.Problems.Count > 0)
            page.Add(new ActionBar(null, null, new LinkButton("/learn", "progress.practise", ButtonKind.Primary) { IconName = "play" }));

        // the family block of the draft comes at the end of the side column, once base knows groups of people
        page.Add(new MainSide([new With(Figures), new With(Minutes), new With(Problems)], [new With(Words), new With(Next)]));
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static DateOnly Today(in Html h) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(h.Context.Now, h.Context.Zone).DateTime);

    private IComponent Figures(ref Html h)
    {
        Span<char> b = stackalloc char[Format.BufferSize];
        var remembered = _n.Remembered is { } share ? new string(b[..Format.Percent(b, share, 0, h.Texts.Format)]) : "–";
        var minutes = h.Plain("progress.minutes_value").Replace("{n}", new string(b[..Format.Number(b, _n.MinutesPerDay, 0, h.Texts.Format)]), StringComparison.Ordinal);
        return new NumberStrip("nav.progress",
            new NumberBox(Ic.Book, _n.WordsLearnt, "progress.learnt"),
            new NumberBox(Ic.CheckCircle, remembered, "progress.remembered"),
            new NumberBox(Ic.Clock, minutes, "progress.average"));
    }

    // the daily goal: base's chart has no goal line, so the days that reached it are a series of their own
    private IComponent Minutes(ref Html h)
    {
        var first = Today(h).AddDays(1 - _n.MinutesByDay.Count);
        var points = new ChartPoint[_n.MinutesByDay.Count];
        for (var i = 0; i < points.Length; i++)
        {
            var m = _n.MinutesByDay[i];
            points[i] = new ChartPoint("", m >= _goal ? [m, 0] : [0, m]) { Day = first.AddDays(i) };
        }
        ChartSeries[] series =
        [
            new(h.Plain("progress.goal_hit").Replace("{minutes}", Num(_goal), StringComparison.Ordinal), Tone: "ok"),
            ChartSeries.Keyed("progress.goal_under", tone: "neutral"),
        ];
        return new Chart("minutes", series, points) { TitleKey = "progress.minutes", Kind = ChartKind.BarsStacked, Height = 160 };
    }

    private IComponent Problems(ref Html h)
    {
        var confused = h.Plain("progress.confused_with");
        Column<ProblemWord>[] columns =
        [
            new("progress.col.word", static (ref Html h, ProblemWord r) => { h.Open(Tag.Strong); h.Text(r.Indonesian); h.Close(Tag.Strong); })
                { Link = static (ref Html h, ProblemWord r) => h.SetUrl(Attr.Href, "/words?panel=", r.WordId) },
            new("progress.col.german", static (ref Html h, ProblemWord r) => h.Text(r.German)),
            new("progress.col.confused", static (ref Html h, ProblemWord r) => h.Text(r.ConfusedWith is { } w ? Named(w) : "–"))
                { PhoneText = r => r.ConfusedWith is { } w ? confused.Replace("{word}", Named(w), StringComparison.Ordinal) : "" },
            new("progress.col.wrong", static (ref Html h, ProblemWord r) => Badge.OfText(Num(r.Wrong) + "×", BadgeKind.Danger).Write(ref h)) { Width = ColumnWidth.Narrow },
            new("progress.col.last", static (ref Html h, ProblemWord r) =>
            {
                var today = Today(h);
                if (r.LastWrong == today) h.T("fmt.today");
                else if (r.LastWrong == today.AddDays(-1)) h.T("fmt.yesterday");
                else h.ShortDate(r.LastWrong);
            }) { PhoneHide = true, Width = ColumnWidth.Medium },
        ];
        return new Table<ProblemWord>(_n.Problems, columns, "progress.problems.none")
        {
            LabelKey = "progress.problems",
            Explorer = true,
            Key = "problems",
            Head = new BlockTitle(new T("progress.problems")),
            KeepHeadWhenEmpty = true,
            Empty = new EmptyState(Ic.CheckCircle, "progress.problems.none", "progress.problems.none_text") { Compact = true },
        };
    }

    private static string Named(ConfusedWord w) => w.Indonesian + " (" + w.German + ")";

    private IComponent Words(ref Html h)
    {
        ChartSeries[] series =
        [
            ChartSeries.Keyed("progress.strong", tone: "ok"), ChartSeries.Keyed("progress.learning", colour: 0),
            ChartSeries.Keyed("progress.problem", tone: "danger"), ChartSeries.Keyed("progress.new", tone: "neutral"),
        ];
        var s = _n.Strength;
        return new Chart("words", series, [new ChartPoint(h.Plain("progress.words"), [s.Strong, s.Learning, s.Problem, s.New])]) { TitleKey = "progress.words", Kind = ChartKind.Donut };
    }

    private IComponent Next(ref Html h)
    {
        var today = Today(h);
        var points = new ChartPoint[_n.DueByDay.Count];
        for (var i = 0; i < points.Length; i++)
        {
            var weekday = ((int)today.AddDays(i).DayOfWeek + 6) % 7 + 1;
            points[i] = new ChartPoint(h.Plain(i == 0 ? "progress.today" : "fmt.weekday." + Num(weekday)), [_n.DueByDay[i]]);
        }
        return new Chart("next", [ChartSeries.Keyed("progress.due", colour: 0)], points) { TitleKey = "progress.next", Kind = ChartKind.Bars, Height = 140 };
    }

    private delegate IComponent Build(ref Html h);

    /// <summary>A part made while it is written, because the person's language, numbers and day are known then (the page's frame is made before).</summary>
    private sealed class With(Build make) : IComponent
    {
        public void Write(ref Html h) => make(ref h).Write(ref h);
    }
}
