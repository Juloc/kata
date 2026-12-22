using System.Globalization;
using Base.Core;
using Base.Ui;
using Kata.Learning;

namespace Kata.Home;

/// <summary>
/// The widget "Heute dran" (SHELL-04), a part at <c>/widgets/today</c> that a desk frames at the tile's size: 1x1 the number of words due and new with its word, 2x1 the number, what is due and new and about how many minutes,
/// and the ring of the daily goal; with nothing left a quiet "all learnt". One service call, the same <see cref="ReadToday"/> as Heute. The whole tile is one link, to /learn, or to the word list for someone who may not learn; it opens
/// in a new tab, because the desk's frame may not navigate the desk and a link in the same tab would open the page inside the tile. No script and no style of its own.
/// </summary>
[Part(Address, "words.read")]
public sealed class TodayWidget(ReadToday read) : Widget
{
    public const string Address = "/widgets/today";

    private static readonly string[] Offered = [WidgetSize.Small, WidgetSize.Wide];

    private TodayNumbers _n = new(0, 0, 0, 0, LearnerSettings.DefaultGoalMinutes, [], 0);
    private bool _mayLearn;

    protected override IReadOnlyList<string> Sizes => Offered;

    protected override async ValueTask LoadData(PageContext c)
    {
        var r = await c.Run(read, default);
        if (!r.Ok) { c.Fail(r.Error!); return; }
        _n = r.Value;
        _mayLearn = c.Allows("learn.write");
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    protected override IComponent Content(string size) =>
        new El(Tag.A, Body(size)).Class("wg-link")
            .Set(Attr.Href, _mayLearn ? "/learn" : "/words")
            .Set(Attr.Target, "_blank")
            .Set(Attr.Rel, "noopener noreferrer");

    private IComponent Body(string size)
    {
        var words = _n.Due + _n.New;
        if (words == 0) return new QuietLine(Ic.CheckCircle, new T("today.widget_none"));
        var number = new Text(Num(words));
        if (size == WidgetSize.Small) return new WidgetNumber(number, new T(words == 1 ? "today.word" : "today.word_many"));

        var goal = Math.Max(1, _n.GoalMinutes);
        var split = new Say(_n.AboutMinutes == 1 ? "today.split_one" : "today.split", ("due", Num(_n.Due)), ("new", Num(_n.New)), ("minutes", Num(_n.AboutMinutes)));
        var ring = new Ring(Math.Min(_n.MinutesToday, goal), goal) { LabelKey = "today.ring_label", State = _n.MinutesToday >= goal ? "ok" : "" };
        return new El(Tag.Div, new El(Tag.Div, new WidgetNumber(number, split)).Class("g"), ring).Class("row");
    }
}
