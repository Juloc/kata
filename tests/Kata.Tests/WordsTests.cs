using System.Reflection;
using Kata.Words;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>The pure logic of the words: the normal form of an answer, and the reading of the starter pack (its SHA-256 and what it leaves out).</summary>
public class AnswerTextTests
{
    [Theory]
    [InlineData("Halo", "halo")]
    [InlineData("  selamat   pagi  ", "selamat pagi")]
    [InlineData("Selamat\tMalam\n", "selamat malam")]
    [InlineData("ＫＯＰＩ", "kopi")]                    // full-width letters are NFKC to the plain ones
    [InlineData("ﬁsh", "fish")]                         // the ligature becomes two letters
    [InlineData("\u00c4\u0308", "\u00e4\u0308")]      // a letter with two marks stays as it is, in lower case
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void Normalize_makes_NFKC_lower_case_single_spaces(string input, string expected) => Assert.Equal(expected, AnswerText.Normalize(input));

    [Fact]
    public void Normalize_of_null_is_empty() => Assert.Equal("", AnswerText.Normalize(null));

    [Fact]
    public void Normalize_composes_a_letter_with_its_accent() => Assert.Equal("é", AnswerText.Normalize("é"));
}

public class StarterPackTests
{
    internal static string Resource(string name)
    {
        var assembly = typeof(StarterImportAtStart).Assembly;
        using var stream = assembly.GetManifestResourceStream("content/starter/" + name) ?? throw new InvalidOperationException(name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static (string Manifest, string[] Parts) Files()
    {
        var manifest = Resource("indonesian-core.json");
        var count = StarterPackReader.ReadManifest(manifest).PartCount;
        return (manifest, [.. Enumerable.Range(1, count).Select(i => Resource($"indonesian-core.json.gz.parts.{i}"))]);
    }

    [Fact]
    public void The_pack_has_570_words_and_25_topics()
    {
        var (manifest, parts) = Files();
        var pack = StarterPackReader.Read(manifest, parts);
        Assert.Equal(570, pack.Entries.Length);
        Assert.Equal(25, pack.Topics.Length);
        Assert.Equal(570, pack.Entries.Select(e => e.ExternalId).Distinct().Count());
        Assert.All(pack.Topics, t => Assert.True(StarterImport.EnglishTopicNames.ContainsKey(t.Slug), t.Slug));
    }

    [Fact]
    public void A_wrong_sha256_stops_the_reading()
    {
        var (manifest, parts) = Files();
        var wrong = System.Text.RegularExpressions.Regex.Replace(manifest, "\"sha256\":\"[0-9a-f]{4}", "\"sha256\":\"0000");
        Assert.NotEqual(manifest, wrong);
        var error = Assert.Throws<InvalidDataException>(() => StarterPackReader.Read(wrong, parts));
        Assert.Contains("SHA-256", error.Message);
    }

    [Fact]
    public void A_changed_part_stops_the_reading()
    {
        var (manifest, parts) = Files();
        parts[1] = parts[1].Length > 8 ? "AAAA" + parts[1][4..] : parts[1];
        Assert.Throws<InvalidDataException>(() => StarterPackReader.Read(manifest, parts));
    }

    [Fact]
    public void A_missing_part_stops_the_reading()
    {
        var (manifest, parts) = Files();
        Assert.Throws<InvalidDataException>(() => StarterPackReader.Read(manifest, parts[..^1]));
    }

    [Fact]
    public void The_examples_of_the_file_are_not_part_of_what_is_read()
    {
        // the record has no member for them (the owner decided: the template sentences are bad), so nothing can reach the database
        Assert.DoesNotContain(typeof(StarterEntry).GetProperties(), p => p.Name.Contains("Example", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>The import against a real database (BASE_TEST_DB): the app imports at its start; a second run changes nothing.</summary>
public class StarterImportTests
{
    private static async Task<long> Count(NpgsqlDataSource db, string sql)
    {
        await using var cmd = db.CreateCommand(sql);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task The_import_is_idempotent_570_words_and_no_duplicates()
    {
        await using var kit = await AppKit.StartAsync();         // the start has imported once
        var db = kit.App.Services.GetRequiredService<NpgsqlDataSource>();
        Assert.Equal(570, await Count(db, "select count(*) from words"));
        Assert.Equal(25, await Count(db, "select count(*) from topics"));
        var answers = await Count(db, "select count(*) from word_answers");
        var forms = await Count(db, "select count(*) from word_forms");
        await StarterImportAtStart.RunAsync(db);                  // a second and a third run
        await StarterImportAtStart.RunAsync(db);
        Assert.Equal(570, await Count(db, "select count(*) from words"));
        Assert.Equal(570, await Count(db, "select count(distinct external_id) from words"));
        Assert.Equal(answers, await Count(db, "select count(*) from word_answers"));
        Assert.Equal(forms, await Count(db, "select count(*) from word_forms"));
        Assert.Equal(570, await Count(db, "select count(*) from word_answers where is_primary"));
        Assert.Equal(0, await Count(db, "select count(*) from words w where not exists (select 1 from word_answers a where a.word = w.id and a.is_primary and a.normalized = lower(btrim(w.indonesian)))"));
    }

    [Fact]
    public async Task The_import_does_not_make_sentences_from_the_examples()
    {
        await using var kit = await AppKit.StartAsync();
        var db = kit.App.Services.GetRequiredService<NpgsqlDataSource>();
        // no table of the app holds a sentence: the examples of the file have no place to go (sentences come with the AI drafts, PLAN.md decision 1)
        Assert.Equal(0, await Count(db, "select count(*) from information_schema.tables where table_schema = current_schema() and table_name in ('sentences', 'examples')"));
        Assert.Equal(0, await Count(db, "select count(*) from words where note like '%Kata Starter%' or note <> ''"));
    }
}
