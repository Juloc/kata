using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kata.Words;

public sealed record StarterTopic(string Slug, string Name);

public sealed record StarterForm(string? BaseWord, string? Prefix, string? Suffix, string? DerivedForm, string? Function, string? Meaning);

/// <summary>One entry of the content file. The file also carries <c>examples</c>; they are not read at all (the owner decided: the template sentences are bad), so the record has no place for them.</summary>
public sealed record StarterEntry(string ExternalId, string Lemma, string? PartOfSpeech, string? Topic, int Difficulty, string? Register, string German, string[]? Alternatives, StarterForm[]? WordForms);

public sealed record StarterSource(string Key, string Name);

public sealed record StarterPack(string Version, StarterSource Source, StarterTopic[] Topics, StarterEntry[] Entries);

/// <summary>The manifest beside the parts: the SHA-256 of the file the parts make together, and how many parts there are.</summary>
public sealed record StarterManifest(string Sha256, int PartCount);

/// <summary>
/// Reads the starter words from their files (the manifest and the parts of a base64 text of a gzip file, as the content repository keeps them): the parts are put together, decoded, checked against
/// the manifest's SHA-256 (the hash of the decoded gzip bytes), and only then unpacked. A wrong hash is an error, never a half import. Pure: it takes the texts, not the files.
/// </summary>
public static class StarterPackReader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static StarterManifest ReadManifest(string manifestJson) =>
        JsonSerializer.Deserialize<StarterManifest>(manifestJson, Json) ?? throw new InvalidDataException("The manifest of the starter words is empty.");

    /// <exception cref="InvalidDataException">The number of parts or the SHA-256 does not match the manifest, or the content is no valid pack.</exception>
    public static StarterPack Read(string manifestJson, IReadOnlyList<string> parts)
    {
        var manifest = ReadManifest(manifestJson);
        if (parts.Count != manifest.PartCount) throw new InvalidDataException($"The manifest names {manifest.PartCount} parts, there are {parts.Count}.");
        byte[] gzip;
        try { gzip = Convert.FromBase64String(string.Concat(parts).Trim()); }
        catch (FormatException) { throw new InvalidDataException("The parts of the starter words are no base64 text."); }
        if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(gzip)), manifest.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The SHA-256 of the starter words does not match the manifest: nothing was imported.");
        using var input = new GZipStream(new MemoryStream(gzip), CompressionMode.Decompress);
        var pack = JsonSerializer.Deserialize<StarterPack>(input, Json) ?? throw new InvalidDataException("The starter words are empty.");
        if (pack.Entries is null || pack.Topics is null || pack.Source is null) throw new InvalidDataException("The starter words lack entries, topics or a source.");
        return pack;
    }
}
