using Npgsql;

namespace Kata.Learning;

/// <summary>The statements the learning services share. Words are content of the app; a person's rows name the person in each statement that reads them (DATA-03).</summary>
internal static class LearnSql
{
    public const string Words = """
        select w.id, w.indonesian, w.german, w.topic, w.part_of_speech,
               coalesce((select a.text from word_answers a where a.word = w.id and a.is_primary), w.indonesian),
               array(select a.text from word_answers a where a.word = w.id order by a.is_primary desc, a.id)
        from words w
        """;

    public const string OneWord = Words + " where w.id = $1 and w.status = 'published'";

    /// <summary>The words that look like the word $1 (same topic $2 first, then the same part of speech $3): the pool for the wrong choices.</summary>
    public const string Pool = Words + " where w.status = 'published' and w.id <> $1 order by (w.topic = $2) desc nulls last, (w.part_of_speech = $3) desc, random() limit 60";

    public static WordWithAnswers Word(NpgsqlDataReader r) =>
        new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5), r.GetFieldValue<string[]>(6));
}
