using Base.Ui;

namespace Kata.Words;

/// <summary>
/// The details of one word, folded open under its row (decision 882): topic and part of speech, the other answers that count, when the word comes again and the person's own answers.
/// ONE writer for two ways in: the page of the list writes it when its address says <c>?panel=&lt;id&gt;</c> (what works without script, PAGE-01), and <see cref="WordPanelPart"/> answers it alone when a click on a row asks for it.
/// An example sentence has no place yet: the app holds none.
/// </summary>
internal static class WordDetails
{
    private const string None = "–";

    public static void Write(ref Html h, WordDetail d)
    {
        var topic = d.Word.Topic is null ? "" : WordWords.TopicName(ref h, d.Word);
        var kind = topic.Length == 0 ? d.PartOfSpeech : d.PartOfSpeech.Length == 0 ? topic : topic + " · " + d.PartOfSpeech;
        var also = string.Join(", ", d.Accepted.Where(a => !string.Equals(a, d.Word.Indonesian, StringComparison.OrdinalIgnoreCase)));

        h.Open(Tag.Dl); h.Class("facts"u8);
        Term(ref h, "words.col.topic");
        h.Open(Tag.Dd); h.Text(kind.Length == 0 ? None : kind); h.Close(Tag.Dd);
        Term(ref h, "words.also");
        h.Open(Tag.Dd); h.Text(also.Length == 0 ? None : also); h.Close(Tag.Dd);
        Term(ref h, "words.next");
        h.Open(Tag.Dd);
        if (d.NextReview is not { } due) h.Text(None);
        else if (due <= h.Context.Now) h.T("words.next.due");
        else h.ShortDate(due);
        h.Close(Tag.Dd);
        Term(ref h, "words.answers");
        h.Open(Tag.Dd); Answers(ref h, d.Answers); h.Close(Tag.Dd);
        h.Close(Tag.Dl);
    }

    private static void Term(ref Html h, string key) { h.Open(Tag.Dt); h.T(key); h.Close(Tag.Dt); }

    /// <summary>Right and wrong. The service gives the newest answers only, so a full list says that it counts just those.</summary>
    private static void Answers(ref Html h, IReadOnlyList<WordAnswerRow> answers)
    {
        if (answers.Count == 0) { h.T("words.answers.none"); return; }
        var right = answers.Count(a => a.Correct);
        h.T(answers.Count < ReadWord.MaxAnswers ? "words.answers.count" : "words.answers.last",
            ("n", Number(answers.Count)), ("right", Number(right)), ("wrong", Number(answers.Count - right)));
    }

    private static string Number(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>The details as a part of their own: the answer of <see cref="WordPanelPart"/>.</summary>
internal sealed class WordDetailsBox(WordDetail word) : IComponent
{
    public void Write(ref Html h) => WordDetails.Write(ref h, word);
}

/// <summary>The words that depend on the language of the person: the name of a topic in German or English.</summary>
internal static class WordWords
{
    public static string TopicName(ref Html h, WordRow r) => h.Texts.Language == "en" ? r.TopicEn : r.TopicDe;
}

/// <summary>The details of a word as a part: the answer to a click on a row of the list (script). The same permission as the list; an id that is no word is 404.</summary>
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

    public override IComponent Define() => new WordDetailsBox(_word);
}
