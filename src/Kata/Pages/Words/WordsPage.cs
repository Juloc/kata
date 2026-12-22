using Base.Core;
using Base.Ui;

namespace Kata.Words;

/// <summary>The topic chips of the list: "All" and one chip per topic with its name in the person's language and its count. Written by a component because the language is known when it is written (the page's frame is made before).</summary>
internal sealed class TopicChips(IReadOnlyList<TopicRow> topics, string? current, Func<string?, string> address) : IComponent
{
    public void Write(ref Html h)
    {
        var en = h.Texts.Language == "en";
        var total = 0;
        foreach (var t in topics) total += t.Count;
        var chips = new Chip[topics.Count + 1];
        chips[0] = new Chip(address(null), "words.topic.all", On: current is null, Count: total);
        for (var i = 0; i < topics.Count; i++)
            chips[i + 1] = new Chip(address(topics[i].Slug), null, On: topics[i].Slug == current, Text: en ? topics[i].NameEn : topics[i].NameDe, Count: topics[i].Count);
        new Chips("words.topics", chips).Write(ref h);
    }
}

/// <summary>
/// The word list, as an explorer table (decision 421) in the form of the owner's draft: a search in the Indonesian or the German word (the server asks, so all 570 words are searched, not the page on
/// the screen), the chips of the topics (one row that is swiped on a phone), the words by cursor in the order of the Indonesian word, each with the person's strength mark, the speaker and a chevron. A click on a row
/// folds its details open under it (decision 882), on a wide screen and on a phone; <c>?panel=&lt;id&gt;</c> writes them on the page itself, which is what the chevron does without script.
/// The sources (the licence the words ask to be named under) are one link below the list.
/// </summary>
[Page("/words", "words.read")]
public sealed class WordsPage(ListWords readList, ReadWord readOne) : Page
{
    private WordList _list = new(new Page<WordRow>([], null), []);
    private string _query = "";
    private string? _topic;
    private WordDetail? _open;

    private string? _after;
    private string _sort = WordsQuery.ByIndonesian;
    private bool _descending;

    private static readonly Column<WordRow>[] Columns =
    [
        new("words.col.indonesian", static (ref Html h, WordRow r) => { h.Open(Tag.Strong); h.Text(r.Indonesian); h.Close(Tag.Strong); }) { SortKey = WordsQuery.ByIndonesian },
        new("words.col.german", static (ref Html h, WordRow r) => h.Text(r.German)) { SortKey = WordsQuery.ByGerman },
        new("words.col.topic", static (ref Html h, WordRow r) => h.Text(WordWords.TopicName(ref h, r))) { From = ColumnFrom.M, PhoneHide = true, SortKey = WordsQuery.ByTopic },
        // on a phone the mark stands after the German word in the second line
        new("words.col.state", static (ref Html h, WordRow r) => Strength(ref h, r.Strength)) { State = true },
    ];

    /// <summary>The strength of the word for this person (<c>new</c>, <c>learning</c>, <c>strong</c>, <c>problem</c>): a badge with its icon, never a colour alone.</summary>
    private static void Strength(ref Html h, string strength)
    {
        var (key, kind, icon) = strength switch
        {
            "strong" => ("words.state.strong", "ok", Ic.Check),
            "learning" => ("words.state.learning", "info", Ic.Refresh),
            "problem" => ("words.state.problem", "danger", Ic.Alert),
            _ => ("words.state.new", "accent", Ic.Plus),
        };
        Badge.Write(ref h, key, kind, icon, true);
    }

    public override async ValueTask Load(PageContext c)
    {
        _query = Clean(c.Query("q"), ListWords.MaxSearch);
        var topic = Clean(c.Query("topic"), ListWords.MaxTopic + 1);
        _topic = topic.Length is > 0 and <= ListWords.MaxTopic ? topic : null;
        (_sort, _descending) = TableSort.Parse(c.Query(TableSort.SortField), c.Query(TableSort.DirField), WordsQuery.SortKeys, WordsQuery.ByIndonesian, false);
        _after = string.IsNullOrEmpty(c.Query("after")) ? null : c.Query("after");
        var result = await c.Run(readList, new WordsQuery(_after, PageRequest.DefaultLimit, _query.Length == 0 ? null : _query, _topic, _sort, _descending, c.Caller?.Language == "en"));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _list = result.Value;
        // the row the address asks for, when it is one of the rows on the page: the same service and permission as the part; no id or another one opens nothing and is no error
        if (Ids.TryParse(c.Query(TablePanel<WordRow>.Query), out var openId) && _list.Words.Items.Any(w => w.Id == openId)
            && await c.Run(readOne, openId) is { Ok: true } one) _open = one.Value;
    }

    /// <summary>A value of the address without control characters (the service refuses them), trimmed and cut to <paramref name="max"/>.</summary>
    private static string Clean(string? value, int max)
    {
        var s = new string([.. (value ?? "").Where(ch => !char.IsControl(ch))]).Trim();
        return s.Length > max ? s[..max] : s;
    }

    /// <summary>The address of this list with its search and topic kept (and a cursor, for the next page).</summary>
    private string Address(string? topic, string? after, bool sort = true)
    {
        var parts = new List<string>(3);
        if (_query.Length > 0) parts.Add("q=" + Uri.EscapeDataString(_query));
        if (topic is not null) parts.Add("topic=" + Uri.EscapeDataString(topic));
        if (sort && (_sort != WordsQuery.ByIndonesian || _descending)) { parts.Add(TableSort.SortField + "=" + _sort); parts.Add(TableSort.DirField + "=" + (_descending ? "desc" : "asc")); }
        if (after is not null) parts.Add("after=" + Uri.EscapeDataString(after));
        return parts.Count == 0 ? "/words" : "/words?" + string.Join('&', parts);
    }

    public override void Define(PageBody page)
    {
        page.Title("words.title").Sub("words.sub");
        var filtered = _query.Length > 0 || _topic is not null;
        IComponent empty = filtered ? new EmptyState(Ic.Search, "words.none.title", "words.none.text") : new EmptyState(Ic.Book, "words.empty.title", "words.empty.text");
        List<(string, string)> keep = [];
        if (_topic is not null) keep.Add(("topic", _topic));
        if (_sort != WordsQuery.ByIndonesian || _descending) { keep.Add((TableSort.SortField, _sort)); keep.Add((TableSort.DirField, _descending ? "desc" : "asc")); }
        var bar = new El(Tag.Div,
            new Toolbar("words.search", "/words") { SearchValue = _query, SearchPlaceholderKey = "words.search", Keep = keep },
            new TopicChips(_list.Topics, _topic, slug => Address(slug, null))).Class("table-bar-head");
        var shown = new El(Tag.Div, new Say("table.shown", ("n", _list.Words.Items.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))), new Pager(_list.Words.Next is { } next ? Address(_topic, next) : null)).Class("table-foot-row");
        var openId = _open?.Word.Id;
        page.Add(new Table<WordRow>(_list.Words.Items, Columns, "words.empty.title")
        {
            LabelKey = "words.title",
            Explorer = true,
            Sort = new TableSort(_sort, _descending, Address(_topic, null, sort: false)),
            Key = "words",
            Head = bar,
            Foot = shown,
            // a click on a row folds its details open under it (script; the part answers them alone); the chevron is the link to the same address, which is the way without script
            Panel = new TablePanel<WordRow>("/words/", "/panel", static r => r.Id)
            {
                IsOpen = r => r.Id == openId,
                Under = new TableUnder<WordRow>(Address(_topic, _after), (ref Html h, WordRow _) => WordDetails.Write(ref h, _open!)),
            },
            Empty = empty,
            // the speaker of every row in the same place, left of the chevron
            Actions = static (ref Html h, WordRow r) => new SpeakButton(r.Indonesian, "id-ID") { Rate = 0.9 }.Write(ref h),
        });
        page.Add(new El(Tag.P, new LinkButton("/words/sources", "words.sources", ButtonKind.Quiet) { IconName = Ic.Info }));
    }
}
