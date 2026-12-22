using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Base.Accounts;
using Base.Core;
using Base.Data;
using Base.Service;
using Kata.Learning;
using Kata.Lessons;
using Kata.Logic.Learning;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>Kata through the tool door of the base (<c>POST /api/mcp/v1</c>, an access token as the bearer): which tools there are, what they answer, and that each person only ever reaches their own learning.</summary>
public class ToolDoorTests
{
    private static T Svc<T>(AppKit kit) where T : notnull => kit.App.Services.GetRequiredService<T>();

    /// <summary>A service as a signed-in person, as a page calls it.</summary>
    private static async Task<Result<TOut>> As<TIn, TOut>(AppKit kit, string session, Service<TIn, TOut> service, TIn input)
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var request = scope.ServiceProvider.GetRequiredService<RequestScope>();
        await request.ResolveCallerAsync(session, CancellationToken.None);
        return await request.Run(service, input, CancellationToken.None);
    }

    /// <summary>An access token of a person (what the page /settings/access-tokens makes after its "Really?").</summary>
    private static async Task<string> TokenOf(AppKit kit, Guid person)
    {
        await using var tx = await SqlTx.BeginAsync(Svc<NpgsqlDataSource>(kit), CancellationToken.None);
        var made = await Svc<AccessTokenStore>(kit).CreateAsync(tx, person, person, "test", 1, readOnly: false, DateTimeOffset.UtcNow, CancellationToken.None);
        await tx.CommitAsync(CancellationToken.None);
        return made!.Token;
    }

    private static async Task<JsonElement> Door(AppKit kit, string token, object rpc)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp/v1") { Content = new StringContent(JsonSerializer.Serialize(rpc), Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await kit.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    /// <summary>Calls a tool; returns whether it failed and the text of its answer.</summary>
    private static async Task<(bool IsError, string Text)> Tool(AppKit kit, string token, string name, object? arguments = null)
    {
        var body = await Door(kit, token, new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name, arguments = arguments ?? new { } } });
        var result = body.GetProperty("result");
        return (result.GetProperty("isError").GetBoolean(), result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    /// <summary>The answer of a tool call that must succeed.</summary>
    private static async Task<JsonElement> Ask(AppKit kit, string token, string name, object? arguments = null)
    {
        var (isError, text) = await Tool(kit, token, name, arguments);
        Assert.False(isError, name + ": " + text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<List<string>> Strings(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = Svc<NpgsqlDataSource>(kit).CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await using var r = await cmd.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await r.ReadAsync()) rows.Add(r.IsDBNull(0) ? "" : r.GetValue(0).ToString()!);
        return rows;
    }

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = Svc<NpgsqlDataSource>(kit).CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>A starter word with its primary answer and its German.</summary>
    private static async Task<(Guid Id, string Answer, string German)> AWord(AppKit kit)
    {
        await using var cmd = Svc<NpgsqlDataSource>(kit).CreateCommand(
            "select w.id, a.text, w.german from words w join word_answers a on a.word = w.id and a.is_primary where w.status = 'published' order by w.external_id limit 1");
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return (r.GetGuid(0), r.GetString(1), r.GetString(2));
    }

    [Fact]
    public async Task The_tool_list_holds_every_tool_with_its_hints()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, _) = await kit.AddPersonAsync("Tools List", "admin");
        var token = await TokenOf(kit, person);

        var body = await Door(kit, token, new { jsonrpc = "2.0", id = 1, method = "tools/list", @params = new { all = true } });
        var tools = body.GetProperty("result").GetProperty("tools").EnumerateArray()
            .ToDictionary(t => t.GetProperty("name").GetString()!, t => t.GetProperty("annotations"));

        string[] reads = ["list_lessons", "list_sources", "list_words", "next_card", "read_learner_settings", "read_today", "read_word"];
        Assert.Equal(reads.Order(StringComparer.Ordinal), tools.Keys.Order(StringComparer.Ordinal));
        foreach (var (name, hints) in tools)
        {
            Assert.True(hints.GetProperty("readOnlyHint").GetBoolean() == reads.Contains(name), name + " readOnlyHint");
            Assert.False(hints.GetProperty("destructiveHint").GetBoolean(), name + " destructiveHint");
        }
    }

    [Fact]
    public async Task Next_card_never_holds_the_solution()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Tools Next", "admin");
        var token = await TokenOf(kit, person);

        async Task<JsonElement> Checked()
        {
            var next = await Ask(kit, token, "next_card");
            Assert.False(next.GetProperty("done").GetBoolean());
            var card = next.GetProperty("card");
            // nothing but these: no choices (one of them would be the answer)
            Assert.Equal(["clientEventId", "isNew", "mode", "prompt", "wordId"], card.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            var answers = await Strings(kit, "select text from word_answers where word = $1", card.GetProperty("wordId").GetGuid());
            Assert.NotEmpty(answers);
            Assert.All(answers, a => Assert.False(ExerciseSafety.ContainsWholeAnswer(card.GetProperty("prompt").GetString(), a), a));
            return card;
        }

        // every new word of a day (chosen from four on the page), each answered wrong to get the next one
        Guid first = default;
        for (var i = 0; i < 10; i++)
        {
            var card = await Checked();
            var word = card.GetProperty("wordId").GetGuid();
            if (i == 0) first = word;
            Assert.True((await As(kit, session, Svc<CheckAnswer>(kit), new CheckAnswerInput(word, "zzzzzz", card.GetProperty("clientEventId").GetGuid()))).Ok);
        }
        // a strong card that is typed
        await Exec(kit, "update cards set reps = 6, stability = 30, due_at = now() - interval '2 days' where user_id = $1 and word = $2", person, first);
        Assert.Equal((int)ResponseMode.Typed, (await Checked()).GetProperty("mode").GetInt32());
    }

    [Fact]
    public async Task The_reads_show_a_person_only_their_own_learning()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, sessionA) = await kit.AddPersonAsync("Tools A", "admin");
        var (b, _) = await kit.AddPersonAsync("Tools B", "admin");
        var (tokenA, tokenB) = (await TokenOf(kit, a), await TokenOf(kit, b));
        var (word, answer, german) = await AWord(kit);
        Assert.True((await As(kit, sessionA, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Easy))).Ok);
        Assert.True((await As(kit, sessionA, Svc<SaveLearnerSettings>(kit), new LearnerSettings(NewPerDay: 3))).Ok);
        Assert.True((await As(kit, sessionA, Svc<MarkLessonDone>(kit), new MarkLesson("zahlen"))).Ok);

        static string StrengthIn(JsonElement list, Guid id) =>
            list.GetProperty("words").GetProperty("items").EnumerateArray().Single(w => w.GetProperty("id").GetGuid() == id).GetProperty("strength").GetString()!;
        Assert.Equal("learning", StrengthIn(await Ask(kit, tokenA, "list_words", new { search = german, limit = 200 }), word));
        Assert.Equal("new", StrengthIn(await Ask(kit, tokenB, "list_words", new { search = german, limit = 200 }), word));

        var mine = await Ask(kit, tokenA, "read_word", new { id = word });
        Assert.Equal(answer, mine.GetProperty("answers")[0].GetProperty("given").GetString());
        Assert.Contains(answer, mine.GetProperty("accepted").EnumerateArray().Select(x => x.GetString()));
        Assert.True(mine.TryGetProperty("nextReview", out _));
        var theirs = await Ask(kit, tokenB, "read_word", new { id = word });
        Assert.Equal(0, theirs.GetProperty("answers").GetArrayLength());
        Assert.False(theirs.TryGetProperty("nextReview", out _));
        Assert.Equal("new", theirs.GetProperty("word").GetProperty("strength").GetString());

        var today = await Ask(kit, tokenB, "read_today");
        Assert.Equal(0, today.GetProperty("doneToday").GetInt32());
        Assert.Equal(0, today.GetProperty("days").GetArrayLength());
        Assert.Equal(1, (await Ask(kit, tokenA, "read_today")).GetProperty("doneToday").GetInt32());

        Assert.Equal(10, (await Ask(kit, tokenB, "read_learner_settings")).GetProperty("newPerDay").GetInt32());
        Assert.Equal(3, (await Ask(kit, tokenA, "read_learner_settings")).GetProperty("newPerDay").GetInt32());

        Assert.All((await Ask(kit, tokenB, "list_lessons")).EnumerateArray(), l => Assert.False(l.GetProperty("done").GetBoolean()));
        Assert.Contains((await Ask(kit, tokenA, "list_lessons")).EnumerateArray(), l => l.GetProperty("slug").GetString() == "zahlen" && l.GetProperty("done").GetBoolean());

        // the key of a source survives the door (a member ending in "key" would be removed)
        Assert.Equal("kata-starter", (await Ask(kit, tokenB, "list_sources"))[0].GetProperty("source").GetString());
    }
}
