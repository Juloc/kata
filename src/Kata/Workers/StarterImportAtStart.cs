using System.Reflection;
using Base.Data;
using Npgsql;

namespace Kata.Words;

/// <summary>
/// The starter words come in once at start, after the migrations: the files are embedded in the app (<c>content/starter/</c> of the repository), the pack is read and checked, and
/// <see cref="StarterImport"/> runs in ONE transaction. It is idempotent, so every start may run it. A failure (a wrong hash) stops the start with its reason and leaves the data as it was.
/// </summary>
public static class StarterImportAtStart
{
    private const string Prefix = "content/starter/";

    public static async Task RunAsync(NpgsqlDataSource write, CancellationToken ct = default)
    {
        var assembly = typeof(StarterImportAtStart).Assembly;
        var manifest = Text(assembly, "indonesian-core.json");
        var count = StarterPackReader.ReadManifest(manifest).PartCount;
        var parts = Enumerable.Range(1, count).Select(i => Text(assembly, $"indonesian-core.json.gz.parts.{i}")).ToArray();
        var pack = StarterPackReader.Read(manifest, parts);
        await using var tx = await SqlTx.BeginAsync(write, ct);
        try
        {
            await StarterImport.RunAsync(tx, pack, ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static string Text(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(Prefix + name) ?? throw new InvalidDataException($"The starter file {name} is not in the app.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
