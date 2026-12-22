using System.Globalization;
using Base.Core;
using Base.Ui;
using Kata.Learning;
using Kata.Lessons;

namespace Kata.Home;

/// <summary>
/// Heute: the start of the day (PLAN.md, main screen 1). The big card "Heute dran" (the words, what is due and new, about how many minutes) is one link to /learn, or to the word list for
/// someone who may not learn; the same way stands in the page's actions. The daily goal as a ring stands beside it on a wide screen, the lessons as tiles under both.
/// It reads two services (<see cref="ReadToday"/>, <see cref="ListLessons"/>) and works without script.
/// </summary>
[Page("/", "words.read")]
public sealed class TodayPage(ReadToday read, ListLessons lessons) : Page
{
    private bool _mayLearn;
    private TodayNumbers _n = new(0, 0, 0, 0, LearnerSettings.DefaultGoalMinutes, [], 0);
    private IReadOnlyList<LessonRow> _lessons = [];

    public override async ValueTask Load(PageContext c)
    {
        var today = await c.Run(read, default);
        if (!today.Ok) { c.Fail(today.Error!); return; }
        var list = await c.Run(lessons, default);
        if (!list.Ok) { c.Fail(list.Error!); return; }
        (_n, _lessons) = (today.Value, list.Value);
        _mayLearn = c.Allows("learn.write");
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    public override void Define(PageBody page)
    {
        page.Title("nav.today").Layout("columns");
        var words = _n.Due + _n.New;
        // whoever may not learn (a reader) is led to the word list instead
        var (href, action, icon) = _mayLearn ? ("/learn", "today.start", "play") : ("/words", "today.words", Ic.List);
        // the goal: the minutes of today against the goal; the ring is "ok" once it is reached
        var goal = Math.Max(1, _n.GoalMinutes);
        var ring = new Ring(Math.Min(_n.MinutesToday, goal), goal) { LabelKey = "today.ring_label", State = _n.MinutesToday >= goal ? "ok" : "" };
        var goalCard = new Card("today.goal", ring, new Muted(new Say("today.goal_line", ("minutes", Num(_n.MinutesToday)), ("goal", Num(goal)))));

        if (words == 0)
            page.Add(new Card(null, new RowList(new ListRow(new Lead(Ic.CheckCircle, "c"), new T("today.none_title"), new T("today.none_text")))));
        else
        {
            page.Add(new ActionBar(null, null, new LinkButton(href, action, ButtonKind.Primary) { IconName = icon }));
            page.Add(new Card(null, new RowList(new ListRow(null, new T("today.due_title"), null)
            {
                Href = href,
                Extra =
                [
                    new WidgetNumber(new Text(Num(words)), new T(words == 1 ? "today.word" : "today.word_many")),
                    new Muted(new Say(_n.AboutMinutes == 1 ? "today.split_one" : "today.split", ("due", Num(_n.Due)), ("new", Num(_n.New)), ("minutes", Num(_n.AboutMinutes)))),
                    new QuietLine(icon, new T(_mayLearn ? "today.tap" : "today.words")),
                ],
            })));
        }

        page.Add(goalCard);

        page.Add(new Card("today.lessons", new RowList(_lessons.Select(l => (IComponent)new ListRow(
            new Lead(l.Done ? Ic.CheckCircle : Ic.Book, "c"), new T(l.TitleKey), new T("lesson." + l.Slug + ".line"),
            l.Done ? Badge.Ok("today.lesson_done") : Badge.Info("today.lesson_new"))
        { Href = "/lessons/" + l.Slug })) { Variant = ListVariant.Tiles }) { Wide = true });
        // the family block of the draft comes here, a wide card after the lessons (another branch)
    }
}
