using Base.Ui;

namespace Kata.Words;

/// <summary>
/// The panel of one word beside the list (decision 421): German, part of speech, topic, difficulty and the forms. ONE builder for two ways in: the page of the list writes it when its address says
/// <c>?panel=&lt;id&gt;</c> (what works without script, PAGE-01), and <see cref="WordPanelPart"/> answers it as a fragment when a click on a row asks for it. A place is kept for the strength of the word
/// (new, learning, strong, problem): it comes with the learning data.
/// </summary>
internal static class WordPanel
{
    private sealed class Body(WordDetail d) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.P); h.Class("word-german"u8); h.Text(d.Word.German); h.Close(Tag.P);
            h.Open(Tag.Dl); h.Class("facts"u8);
            if (d.PartOfSpeech.Length > 0) { h.Open(Tag.Dt); h.T("words.pos"); h.Close(Tag.Dt); h.Open(Tag.Dd); h.Text(d.PartOfSpeech); h.Close(Tag.Dd); }
            if (d.Word.Topic is not null) { h.Open(Tag.Dt); h.T("words.col.topic"); h.Close(Tag.Dt); h.Open(Tag.Dd); h.Text(WordWords.TopicName(ref h, d.Word)); h.Close(Tag.Dd); }
            h.Open(Tag.Dt); h.T("words.difficulty"); h.Close(Tag.Dt);
            h.Open(Tag.Dd); h.T("words.level", ("n", d.Difficulty.ToString(System.Globalization.CultureInfo.InvariantCulture))); h.Close(Tag.Dd);
            h.Close(Tag.Dl);
            if (d.Forms.Count > 0)
            {
                h.Open(Tag.H3); h.Class("word-forms-title"u8); h.T("words.forms"); h.Close(Tag.H3);
                h.Open(Tag.Dl); h.Class("facts"u8);
                foreach (var f in d.Forms)
                {
                    h.Open(Tag.Dt); h.Text(f.Form); h.Close(Tag.Dt);
                    h.Open(Tag.Dd);
                    h.Text(f.BaseWord.Length > 0 ? f.BaseWord + (f.Prefix.Length > 0 ? " + " + f.Prefix : "") + (f.Suffix.Length > 0 ? " + " + f.Suffix : "") : f.Kind);
                    if (f.Meaning.Length > 0) h.Text(" · " + f.Meaning);
                    h.Close(Tag.Dd);
                }
                h.Close(Tag.Dl);
            }
            new SpeakHint().Write(ref h);
        }
    }

    private sealed class Foot(string text) : IComponent
    {
        public void Write(ref Html h) { h.Open(Tag.Div); h.Class("cluster"u8); SpeakButton.Write(ref h, text); h.Close(Tag.Div); }
    }

    /// <param name="closeHref">The list without the panel: the address of the close link (the script closes without a page change).</param>
    public static SidePanel Build(WordDetail d, string closeHref) =>
        new(closeHref, new Body(d)) { Title = d.Word.Indonesian, Foot = new Foot(d.Word.Indonesian) };
}

/// <summary>The words that depend on the language of the person: the name of a topic in German or English.</summary>
internal static class WordWords
{
    public static string TopicName(ref Html h, WordRow r) => h.Texts.Language == "en" ? r.TopicEn : r.TopicDe;
}

/// <summary>The panel of a word as a part: the answer to a click on a row of the list (script). The same permission as the list; an id that is no word is 404.</summary>
[Part("/words/{id:guid}/panel", "words.read")]
public sealed class WordPanelPart(ReadWord read) : Part
{
    private WordDetail _word = null!;

    public override string? TitleKey => "words.title";

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _word = result.Value;
    }

    public override IComponent Define() => WordPanel.Build(_word, "/words");
}
