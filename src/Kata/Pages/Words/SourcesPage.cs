using Base.Core;
using Base.Ui;

namespace Kata.Words;

/// <summary>
/// Where the words come from and under which licence. The starter words are CC BY 4.0: the licence asks that the author is named, so the name stands here, one link away from the word list.
/// Shows each source with its words, licence (a link to the licence text) and attribution. Reads one small table, so the page stays at one call.
/// </summary>
[Page("/words/sources", "words.read")]
public sealed class SourcesPage(ReadSources read) : Page
{
    private IReadOnlyList<SourceRow> _sources = [];

    private sealed class Facts(SourceRow s) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.Dl); h.Class("facts"u8);
            h.Open(Tag.Dt); h.T("sources.licence"); h.Close(Tag.Dt);
            h.Open(Tag.Dd);
            if (s.Url is not null) { h.Open(Tag.A); h.Set(Attr.Href, s.Url); h.NewTab(); h.Text(s.Licence); h.Close(Tag.A); } else h.Text(s.Licence);
            h.Close(Tag.Dd);
            h.Open(Tag.Dt); h.T("sources.attribution"); h.Close(Tag.Dt);
            h.Open(Tag.Dd); h.Text(s.Attribution); h.Close(Tag.Dd);
            h.Open(Tag.Dt); h.T("sources.words"); h.Close(Tag.Dt);
            h.Open(Tag.Dd); h.Text(s.Words.ToString(System.Globalization.CultureInfo.InvariantCulture)); h.Close(Tag.Dd);
            h.Close(Tag.Dl);
        }
    }

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _sources = result.Value;
    }

    public override void Define(PageBody page)
    {
        page.Title("sources.title").Sub("sources.sub").Layout("narrow stack");
        foreach (var s in _sources) page.Add(new Card(null, new El(Tag.H2, new Text(s.Name)), new Facts(s)));
        page.Add(new El(Tag.P, new LinkButton("/words", "sources.back", ButtonKind.Quiet) { IconName = Ic.Left }));
    }
}
