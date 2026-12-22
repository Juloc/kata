using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Words;

/// <summary>
/// One word with its part of speech, difficulty, forms and accepted answers, and the caller's own strength, answers and next review (DATA-03): what the details under a row of the list show. An id that is no published word is "not found".
/// </summary>
[Tool]
public sealed class ReadWord : Service<Guid, WordDetail>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    /// <summary>How many of the newest answers are given.</summary>
    public const int MaxAnswers = 20;

    private const string One = """
        select w.id, w.indonesian, w.german, w.topic, coalesce(t.name_de, ''), coalesce(t.name_en, ''), w.part_of_speech, w.difficulty,
               coalesce(c.reps, 0), coalesce(c.stability, 0), coalesce(c.lapses, 0), c.due_at
        from words w left join topics t on t.slug = w.topic
        left join cards c on c.user_id = $2 and c.word = w.id and c.skill = 'write'
        where w.id = $1 and w.status = 'published'
        """;

    private const string Forms = "select form, kind, base_word, prefix, suffix, meaning from word_forms where word = $1 order by id";

    private const string Accepted = "select text from word_answers where word = $1 order by is_primary desc, id";

    // $1 the word, $2 the person
    private const string Answers = """
        select r.id, r.reviewed_at, r.given_answer, r.correct, r.rating from reviews r join cards c on c.id = r.card
        where r.user_id = $2 and c.user_id = $2 and c.word = $1 and c.skill = 'write'
        order by r.reviewed_at desc, r.id desc limit $3
        """;

    protected override async ValueTask<Result<WordDetail>> Run(Call<Guid> c)
    {
        var batch = c.Sql.Batch();
        var one = batch.Add(One, r => (Word: new WordRow(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5),
            ExerciseMaker.StrengthOf(r.GetInt32(8), r.GetDouble(9), r.GetInt32(10))), PartOfSpeech: r.GetString(6), Difficulty: r.GetInt32(7), Due: r.IsDBNull(11) ? (DateTimeOffset?)null : r.GetFieldValue<DateTimeOffset>(11)), c.In, c.UserId);
        var forms = batch.Add(Forms, r => new WordFormRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)), c.In);
        var accepted = batch.Add(Accepted, r => r.GetString(0), c.In);
        var answers = batch.Add(Answers, r => new WordAnswerRow(r.GetGuid(0), r.GetFieldValue<DateTimeOffset>(1), r.GetString(2), r.GetBoolean(3), (Rating)(r.GetInt16(4) - 1)), c.In, c.UserId, MaxAnswers);
        await batch.RunAsync(c.Ct);
        if (one.Items.Count != 1) return Error.NotFound();
        var w = one.Items[0];
        return new WordDetail(w.Word, w.PartOfSpeech, w.Difficulty, forms.Items, accepted.Items, answers.Items, w.Due);
    }
}
