using Base.Core;
using Base.Service;
using Npgsql;

namespace Kata.Words;

/// <summary>One word with its part of speech, difficulty and forms: what the panel beside the list shows. An id that is no published word is "not found".</summary>
[NoTool("the panel of a word is a page of the app")]
public sealed class ReadWord : Service<Guid, WordDetail>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    private const string One = """
        select w.id, w.indonesian, w.german, w.topic, coalesce(t.name_de, ''), coalesce(t.name_en, ''), w.part_of_speech, w.difficulty
        from words w left join topics t on t.slug = w.topic
        where w.id = $1 and w.status = 'published'
        """;

    private const string Forms = "select form, kind, base_word, prefix, suffix, meaning from word_forms where word = $1 order by id";

    protected override async ValueTask<Result<WordDetail>> Run(Call<Guid> c)
    {
        var batch = c.Sql.Batch();
        var one = batch.Add(One, r => (new WordRow(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetString(5)), r.GetString(6), r.GetInt32(7)), c.In);
        var forms = batch.Add(Forms, r => new WordFormRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)), c.In);
        await batch.RunAsync(c.Ct);
        return one.Items.Count == 1 ? new WordDetail(one.Items[0].Item1, one.Items[0].Item2, one.Items[0].Item3, forms.Items) : Error.NotFound();
    }
}
