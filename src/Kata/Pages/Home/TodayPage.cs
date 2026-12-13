using Base.Ui;
using Kata.Learning;

namespace Kata.Home;

/// <summary>The date line under the greeting: weekday, day and month in the language of the person (the base's day words). A day is a UTC day, like the numbers of <see cref="ReadToday"/>.</summary>
internal sealed class TodayDate : IComponent
{
    public void Write(ref Html h)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        // the base's day label says "today" for the same day; two days apart, in the same year, it is the weekday and the date without the year
        var from = day.DayOfYear <= 180 ? day.AddDays(2) : day.AddDays(-2);
        h.Open(Tag.P); h.Class("muted"u8);
        DayLabel.Write(ref h, day, from);
        h.Close(Tag.P);
    }
}

/// <summary>A list of facts (a name, a number) of the base's <c>facts</c> look.</summary>
internal sealed class TodayFacts(TodayNumbers n) : IComponent
{
    private static void Fact(ref Html h, string key, int value, string? unitKey = null)
    {
        h.Open(Tag.Dt); h.T(key); h.Close(Tag.Dt);
        h.Open(Tag.Dd); h.Number(value); if (unitKey is not null) { h.Text(" "); h.T(unitKey); } h.Close(Tag.Dd);
    }

    public void Write(ref Html h)
    {
        h.Open(Tag.Dl); h.Class("facts"u8);
        Fact(ref h, "today.done_today", n.DoneToday);
        Fact(ref h, "today.minutes_today", n.MinutesToday, "today.minutes_unit");
        h.Close(Tag.Dl);
    }
}

/// <summary>
/// Heute: the start of the day (PLAN.md, main screen 1). The greeting with the date, the big card with today's words (reviews and new) and the Lernen button, the daily goal as a ring, the learning days of the last
/// five weeks as a count (the base has no part for single days; <see cref="MonthSquares"/> are months), and the numbers of today. It reads one service (<see cref="ReadToday"/>) and works without script.
/// </summary>
[Page("/", "words.read")]
public sealed class TodayPage(ReadToday read) : Page
{
    private bool _mayLearn;
    private TodayNumbers _n = new(0, 0, 0, 0, LearnerSettings.DefaultGoalMinutes, []);

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _n = result.Value;
        _mayLearn = c.Allows("learn.write");
    }

    public override void Define(PageBody page)
    {
        page.Title("today.greeting").Layout("columns");
        page.Add(new TodayDate());
        var words = _n.Due + _n.New;
        page.Add(words == 0
            ? new Card(null, new EmptyState(Ic.CheckCircle, "today.none_title", "today.none_text")) { Wide = true }
            : new Card(null,
                new El(Tag.P, new Say("today.count", ("n", words.ToString(System.Globalization.CultureInfo.InvariantCulture)))).Class("today-count"),
                new Muted(new Say("today.split", ("due", _n.Due.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("new", _n.New.ToString(System.Globalization.CultureInfo.InvariantCulture)))),
                // whoever may not learn (a reader) is led to the word list instead
                new El(Tag.P, _mayLearn ? new LinkButton("/learn", "today.start", ButtonKind.Primary) { IconName = Ic.Book } : new LinkButton("/words", "today.words", ButtonKind.Primary) { IconName = Ic.List })) { Wide = true });
        // the goal: the minutes of today against the goal; the ring is "ok" once it is reached
        var goal = Math.Max(1, _n.GoalMinutes);
        page.Add(new Card("today.goal",
            new Ring(Math.Min(_n.MinutesToday, goal), goal) { TextKey = "today.ring_text", LabelKey = "today.ring_label", State = _n.MinutesToday >= goal ? "ok" : "" },
            new Muted(new Say("today.goal_line", ("minutes", _n.MinutesToday.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("goal", goal.ToString(System.Globalization.CultureInfo.InvariantCulture))))));
        // the learning days of the last 35 days: no kit part draws single days (MonthSquares is twelve months, MonthGrid is one month of entries), so a count; a part for days is on the list for the base
        page.Add(new Card("today.days",
            new El(Tag.P, new Say("today.days_count", ("n", _n.Days.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)))).Class("today-count"),
            new Muted("today.days_note")));
        // the lesson tiles: a later step (slice 5) adds them here from ReadLessons
        page.Add(new Card("today.progress", new TodayFacts(_n)));
    }
}
