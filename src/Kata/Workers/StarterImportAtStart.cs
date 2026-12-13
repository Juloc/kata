using System.Reflection;
using Base.Data;
using Npgsql;

namespace Kata.Words;

/// <summary>
/// The starter words come in once at start, after the migrations: the files are embedded in the app (<c>content/starter/</c> of the repository), the pack is read and checked, and
/// <see cref="StarterImport"/> runs in ONE transaction. It is idempotent, and it is skipped when the pack's SHA-256 is the one of the last import (table import_state). A failure (a wrong hash) stops the start with its reason and leaves the data as it was.
/// </summary>
public static class StarterImportAtStart
{
    private const string PackName = "indonesian-core";
    private const string Prefix = "content/starter/";

    public static async Task RunAsync(NpgsqlDataSource write, CancellationToken ct = default)
    {
        var assembly = typeof(StarterImportAtStart).Assembly;
        var manifest = Text(assembly, "indonesian-core.json");
        var info = StarterPackReader.ReadManifest(manifest);
        var count = info.PartCount;
        // the same pack as the last import: nothing to do (no trip per word on every start, and later edits of the words stay)
        if (await Imported(write, info.Sha256, ct)) return;
        var parts = Enumerable.Range(1, count).Select(i => Text(assembly, $"indonesian-core.json.gz.parts.{i}")).ToArray();
        var pack = StarterPackReader.Read(manifest, parts);
        await using var tx = await SqlTx.BeginAsync(write, ct);
        try
        {
            await StarterImport.RunAsync(tx, pack, ct);
            await tx.ExecAsync("insert into import_state (pack, sha256) values ($1, $2) on conflict (pack) do update set sha256 = excluded.sha256, imported_at = now()", ct, PackName, info.Sha256.ToLowerInvariant());
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static async Task<bool> Imported(NpgsqlDataSource db, string sha256, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("select 1 from import_state where pack = $1 and sha256 = $2");
        cmd.Parameters.AddWithValue(PackName);
        cmd.Parameters.AddWithValue(sha256.ToLowerInvariant());
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    private static string Text(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(Prefix + name) ?? throw new InvalidDataException($"The starter file {name} is not in the app.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
