using Base.Core;
using Base.Service;
using System.Text.Json.Serialization;

namespace Kata.Words;

/// <summary>A source of words with its licence and the attribution the licence asks for (shown on the sources card). As JSON the key is <c>source</c>: the tool door removes every member whose name ends in "key".</summary>
public sealed record SourceRow([property: JsonPropertyName("source")] string Key, string Name, string Licence, string? Url, string Attribution, int Words);

/// <summary>The sources of the words with how many published words each holds. A handful of rows, so no cursor is needed.</summary>
[Tool]
public sealed class ListSources : Service<None, IReadOnlyList<SourceRow>>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<IReadOnlyList<SourceRow>>> Run(Call<None> c) =>
        (await c.Sql.QueryAsync("""
            select s.key, s.name, s.licence, s.url, s.attribution, count(w.id)::int
            from sources s left join words w on w.source = s.key and w.status = 'published'
            group by s.key order by s.key
            """, r => new SourceRow(r.GetString(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetInt32(5)), c.Ct)).ToArray();
}
