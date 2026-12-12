using Base.Core;
using Base.Service;
using Npgsql;

namespace Kata.Words;

/// <summary>
/// One bounded page of the words in the order of the Indonesian word, by cursor (LIST-01: the rows after the last one seen, one more than asked, never a count over the rows), with the search in the
/// Indonesian or the German word and the choice of a topic, and the topics with their counts for the chips. Rows and topics travel as ONE batch, so the page stays at one trip. The words are content of
/// the app and belong to nobody, so no statement names an owner (DATA-03 is about a person's rows).
/// </summary>
[NoTool("the word list is a page of the app; a model reads words through the learning step later")]
public sealed class ReadWords : Service<WordsQuery, WordList>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    // $1 limit, $2 and $3 the cursor (the Indonesian word and the id), $4 the topic, $5 the search pattern, $6 whether this is the first page (no cursor)
    private const string Rows = """
        select w.id, w.indonesian, w.german, w.topic, coalesce(t.name_de, ''), coalesce(t.name_en, '')
        from words w left join topics t on t.slug = w.topic
        where w.status = 'published'
          and ($4::text is null or w.topic = $4)
          and ($5::text is null or w.indonesian ilike $5 escape '\' or w.german ilike $5 escape '\')
          and ($6::boolean or (w.indonesian, w.id) > ($2::text, $3::uuid))
        order by w.indonesian, w.id
        limit $1
        """;

    private const string Topics = """
        select t.slug, t.name_de, t.name_en, count(w.id)::int
        from topics t left join words w on w.topic = t.slug and w.status = 'published'
        group by t.slug, t.name_de, t.name_en, t.position
        order by t.position
        """;

    private static WordRow Row(NpgsqlDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5));

    /// <summary>The text between percent signs, with the signs of the pattern itself taken literally.</summary>
    internal static string? Pattern(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static string CursorOf(WordRow r) => Cursor.Encode(r.Indonesian, r.Id.ToString("N"));

    protected override async ValueTask<Result<WordList>> Run(Call<WordsQuery> c)
    {
        var limit = Math.Clamp(c.In.Limit, 1, PageRequest.MaxLimit);          // a limit is never trusted (LIST-01)
        var value = "";
        var id = Guid.Empty;
        var first = !(Cursor.TryDecode(c.In.After, 2, out var parts) && Guid.TryParseExact(parts[1], "N", out id) && (value = parts[0]) is not null);   // a text that is no cursor is the start of the list
        var batch = c.Sql.Batch();
        var rows = batch.Add(Rows, Row, limit + 1, value, id, string.IsNullOrEmpty(c.In.Topic) ? null : c.In.Topic, Pattern(c.In.Search), first);
        var topics = batch.Add(Topics, r => new TopicRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3)));
        await batch.RunAsync(c.Ct);
        return new WordList(Page<WordRow>.From(rows.Items, limit, CursorOf), topics.Items);
    }
}
