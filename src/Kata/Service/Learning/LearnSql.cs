using Kata.Logic.Learning;
using Npgsql;

namespace Kata.Learning;

/// <summary>The statements the learning services share. Words are content of the app; a person's rows name the person in each statement that reads them (DATA-03).</summary>
internal static class LearnSql
{
    /// <summary>The columns of a word as <see cref="Word"/> reads them (the table is named <c>w</c>).</summary>
    public const string WordColumns = """
        w.id, w.indonesian, w.german, w.topic, w.part_of_speech,
               coalesce((select a.text from word_answers a where a.word = w.id and a.is_primary), w.indonesian),
               array(select a.text from word_answers a where a.word = w.id order by a.is_primary desc, a.id)
        """;

    public const string Words = "select " + WordColumns + " from words w";

    public const string OneWord = Words + " where w.id = $1 and w.status = 'published'";

    /// <summary>The words that look like the word $1 (same topic $2 first, then the same part of speech $3): the pool for the wrong choices. The order is stable (never random): the draw among them is made in C# with a seed (see <c>NextCard</c>), so a reload shows the same choices.</summary>
    public const string Pool = Words + " where w.status = 'published' and w.id <> $1 order by (w.topic = $2) desc nulls last, (w.part_of_speech = $3) desc, w.external_id limit 60";

    /// <summary>The published words the person has no card for, easiest first ($1 person, $2 how many to look at). Some of them have no safe exercise (see <see cref="Usable"/>), so look at more than are needed.</summary>
    public const string Unseen = "select " + WordColumns + """

        from words w
        where w.status = 'published' and not exists (select 1 from cards c where c.user_id = $1 and c.word = w.id and c.skill = 'write')
        order by w.difficulty, w.external_id limit $2
        """;

    /// <summary>How many unseen words are looked at: far more than a day's limit, because the words that cannot be asked (the same in both languages) are left out afterwards.</summary>
    public const int UnseenScan = 200;

    /// <summary>The unseen words that can be asked, in order: a word without a safe exercise never takes a place of a day's new words.</summary>
    public static List<WordWithAnswers> Usable(IEnumerable<WordWithAnswers> words) => [.. words.Where(ExerciseMaker.IsUsable)];

    public static WordWithAnswers Word(NpgsqlDataReader r) => Word(r, 0);

    /// <summary>The word whose columns start at <paramref name="o"/> (a row that carries more than the word).</summary>
    public static WordWithAnswers Word(NpgsqlDataReader r, int o) =>
        new(r.GetGuid(o), r.GetString(o + 1), r.GetString(o + 2), r.IsDBNull(o + 3) ? null : r.GetString(o + 3), r.GetString(o + 4), r.GetString(o + 5), r.GetFieldValue<string[]>(o + 6));
}
