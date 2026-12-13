using System.Reflection;
using Kata.Logic.Learning;
using Kata.Words;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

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
        var mismatches = 0;
        await using (var cmd = db.CreateCommand("select w.indonesian, a.normalized from words w join word_answers a on a.word = w.id and a.is_primary"))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                if (rd.GetString(1) != AnswerCheck.Normalize(rd.GetString(0))) mismatches++;
        Assert.Equal(0, mismatches);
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

    [Fact]
    public async Task A_second_start_with_the_same_pack_writes_nothing()
    {
        await using var kit = await AppKit.StartAsync();
        var db = kit.App.Services.GetRequiredService<NpgsqlDataSource>();
        await using (var edit = db.CreateCommand("update words set german = 'edited by an admin' where id = (select id from words order by id limit 1)")) await edit.ExecuteNonQueryAsync();
        await StarterImportAtStart.RunAsync(db);
        Assert.Equal(1, await Count(db, "select count(*) from words where german = 'edited by an admin'"));
        Assert.Equal(1, await Count(db, "select count(*) from import_state"));
    }

    [Fact]
    public async Task An_alternative_the_pack_dropped_is_removed()
    {
        await using var kit = await AppKit.StartAsync();
        var db = kit.App.Services.GetRequiredService<NpgsqlDataSource>();
        var (manifest, parts) = StarterPackTests.Files();
        var pack = StarterPackReader.Read(manifest, parts);
        var entry = pack.Entries.First();
        var withAlt = pack with { Entries = [.. pack.Entries.Select(e => e == entry ? e with { Alternatives = ["zzz kata alt"] } : e)] };
        await Run(db, withAlt);
        Assert.Equal(1, await Count(db, "select count(*) from word_answers where normalized = 'zzz kata alt'"));
        await Run(db, pack with { Entries = [.. pack.Entries.Select(e => e == entry ? e with { Alternatives = [] } : e)] });
        Assert.Equal(0, await Count(db, "select count(*) from word_answers where normalized = 'zzz kata alt'"));
        Assert.Equal(570, await Count(db, "select count(*) from word_answers where is_primary"));
    }

    private static async Task Run(NpgsqlDataSource db, StarterPack pack)
    {
        await using var tx = await Base.Data.SqlTx.BeginAsync(db, default);
        await StarterImport.RunAsync(tx, pack, default);
        await tx.CommitAsync(default);
    }

    private static async Task<Base.Core.Result<WordList>> AsPerson(AppKit kit, string token, WordsQuery q)
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var request = scope.ServiceProvider.GetRequiredService<Base.Service.RequestScope>();
        await request.ResolveCallerAsync(token, CancellationToken.None);
        return await request.Run(kit.App.Services.GetRequiredService<ReadWords>(), q, CancellationToken.None);
    }

    [Fact]
    public async Task A_control_character_in_the_search_or_topic_is_refused_and_one_in_the_cursor_is_the_start()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("reader", "member");
        Assert.False((await AsPerson(kit, token, new WordsQuery(Search: "a\0b"))).Ok);
        Assert.False((await AsPerson(kit, token, new WordsQuery(Topic: "x\0"))).Ok);
        Assert.True((await AsPerson(kit, token, new WordsQuery(Search: "air", Topic: "trinken"))).Ok);
        var badCursor = Base.Core.Cursor.Encode("a\0b", Guid.NewGuid().ToString("N"));
        var start = await AsPerson(kit, token, new WordsQuery(After: badCursor));
        Assert.True(start.Ok);
        Assert.Equal((await AsPerson(kit, token, new WordsQuery())).Value.Words.Items[0].Id, start.Value.Words.Items[0].Id);
        // the page does not fail either
        using var response = await kit.Client.SendAsync(kit.Get("/words?q=%00&topic=%00&after=" + badCursor, token));
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }
}
