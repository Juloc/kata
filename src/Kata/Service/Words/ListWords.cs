using Base.Core;
using Base.Service;
using Kata.Logic.Learning;
using Npgsql;

namespace Kata.Words;

/// <summary>
/// One bounded page of the words in the order of the Indonesian word, by cursor (LIST-01: the rows after the last one seen, one more than asked, never a count over the rows), with the search in the
/// Indonesian or the German word and the choice of a topic, and the topics with their counts for the chips. Rows and topics travel as ONE batch, so the page stays at one trip. The words are content of
/// the app and belong to nobody; each row carries the caller's own strength for the word (<see cref="ExerciseMaker.StrengthOf"/>), read from the caller's cards only (DATA-03).
/// </summary>
[Tool(Main = true)]
public sealed class ListWords : Service<WordsQuery, WordList>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    // $1 limit, $2 the cursor's value of the sort key, $3 and $4 the rest of the cursor (the Indonesian word and the id), $5 the topic, $6 the search pattern, $7 whether this is the first page (no cursor),
    // $8 whether the topic is sorted by its English name, $9 the person (for the strength of each word). The sort key and the way are one of six fixed texts (never taken from the request), so the statement is a constant: keyset paging per key (LIST-01).
    private static string Rows(string key, bool descending)
    {
        var dir = descending ? "desc" : "asc";
        var op = descending ? "<" : ">";
        return $"""
            select w.id, w.indonesian, w.german, w.topic, coalesce(t.name_de, ''), coalesce(t.name_en, ''), coalesce(c.reps, 0), coalesce(c.stability, 0), coalesce(c.lapses, 0)
            from words w left join topics t on t.slug = w.topic
            left join cards c on c.user_id = $9 and c.word = w.id and c.skill = 'write'
            where w.status = 'published'
              and ($5::text is null or w.topic = $5)
              and ($6::text is null or w.indonesian ilike $6 escape '\' or w.german ilike $6 escape '\')
              and ($7::boolean or ({key}, w.indonesian, w.id) {op} ($2::text, $3::text, $4::uuid))
            order by {key} {dir}, w.indonesian {dir}, w.id {dir}
            limit $1
            """;
    }

    private const string TopicKey = "(case when $8::boolean then coalesce(t.name_en, '') else coalesce(t.name_de, '') end)";

    private static readonly Dictionary<(string, bool), string> RowSql = new()
    {
        [(WordsQuery.ByIndonesian, false)] = Rows("w.indonesian", false), [(WordsQuery.ByIndonesian, true)] = Rows("w.indonesian", true),
        [(WordsQuery.ByGerman, false)] = Rows("w.german", false), [(WordsQuery.ByGerman, true)] = Rows("w.german", true),
        [(WordsQuery.ByTopic, false)] = Rows(TopicKey, false), [(WordsQuery.ByTopic, true)] = Rows(TopicKey, true),
    };

    // $1 the search pattern: the chips count the words that match the search
    private const string Topics = """
        select t.slug, t.name_de, t.name_en, count(w.id)::int
        from topics t left join words w on w.topic = t.slug and w.status = 'published'
          and ($1::text is null or w.indonesian ilike $1 escape '\' or w.german ilike $1 escape '\')
        group by t.slug, t.name_de, t.name_en, t.position
        order by t.position
        """;

    private static WordRow Row(NpgsqlDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5),
        ExerciseMaker.StrengthOf(r.GetInt32(6), r.GetDouble(7), r.GetInt32(8)));

    /// <summary>The text between percent signs, with the signs of the pattern itself taken literally.</summary>
    internal static string? Pattern(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static string KeyOf(WordRow r, string sort, bool english) => sort switch
    {
        WordsQuery.ByGerman => r.German,
        WordsQuery.ByTopic => english ? r.TopicEn : r.TopicDe,
        _ => r.Indonesian,
    };

    private static string CursorOf(WordRow r, string sort, bool english) => Cursor.Encode(KeyOf(r, sort, english), r.Indonesian, r.Id.ToString("N"));

    internal const int MaxSearch = 100, MaxTopic = 40, MaxCursor = 400;

    /// <summary>The search and the topic have no control characters (PostgreSQL refuses a NUL byte in a text: that would be a 500) and stay within their lengths; a cursor that is too long or has a control character is the start of the list (see Run).</summary>
    protected override Error? Validate(WordsQuery input)
    {
        var v = new Validator();
        v.OptionalText("search", input.Search, MaxSearch);
        v.OptionalText("topic", input.Topic, MaxTopic);
        if (input.Sort is not null && !WordsQuery.SortKeys.Contains(input.Sort)) v.Fail("sort", Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<WordList>> Run(Call<WordsQuery> c)
    {
        var limit = Math.Clamp(c.In.Limit, 1, PageRequest.MaxLimit);          // a limit is never trusted (LIST-01)
        var sort = c.In.Sort is { } k && WordsQuery.SortKeys.Contains(k) ? k : WordsQuery.ByIndonesian;
        var key = "";
        var indonesian = "";
        var id = Guid.Empty;
        // a text that is no cursor of ours (or has a control character) is the start of the list
        var first = true;
        if (c.In.After is { Length: <= MaxCursor } after && Cursor.TryDecode(after, 3, out var parts) && Guid.TryParseExact(parts[2], "N", out id)
            && parts.Take(2).All(p => p.All(ch => !char.IsControl(ch))))
        {
            (key, indonesian) = (parts[0], parts[1]);
            first = false;
        }
        var batch = c.Sql.Batch();
        var pattern = Pattern(c.In.Search);
        var rows = batch.Add(RowSql[(sort, c.In.Descending)], Row, limit + 1, key, indonesian, id, string.IsNullOrEmpty(c.In.Topic) ? null : c.In.Topic, pattern, first, c.In.English, c.UserId);
        var topics = batch.Add(Topics, r => new TopicRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3)), pattern);
        await batch.RunAsync(c.Ct);
        return new WordList(Page<WordRow>.From(rows.Items, limit, r => CursorOf(r, sort, c.In.English)), topics.Items);
    }
}
