using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Base.Accounts;
using Base.Core;
using Base.Data;
using Base.Service;
using Kata.Learning;
using Kata.Logic.Learning;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>The numbers of the progress page (<see cref="ReadProgress"/>), by the service and by the tool door, and the page itself.</summary>
public class ProgressTests
{
    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static T Svc<T>(AppKit kit) where T : notnull => kit.App.Services.GetRequiredService<T>();

    /// <summary>The service as a signed-in person, with the trips to the database it made.</summary>
    private static async Task<(TOut Value, int Trips)> Run<TIn, TOut>(AppKit kit, string session, Service<TIn, TOut> service, TIn input)
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var request = scope.ServiceProvider.GetRequiredService<RequestScope>();
        await request.ResolveCallerAsync(session, CancellationToken.None);
        var before = request.Trips;
        var result = await request.Run(service, input, CancellationToken.None);
        Assert.True(result.Ok, result.Ok ? "" : result.Error!.Code);
        return (result.Value, request.Trips - before);
    }

    private static async Task<ProgressNumbers> Read(AppKit kit, string session, DateTimeOffset? now = null) =>
        (await Run(kit, session, now is { } at ? new ReadProgress(Svc<Zones>(kit), new At(at)) : Svc<ReadProgress>(kit), default(None))).Value;

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = Svc<NpgsqlDataSource>(kit).CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    private sealed record Word(Guid Id, string Answer, string Indonesian);

    /// <summary>Words whose primary answer is nobody else's answer.</summary>
    private static async Task<List<Word>> Words(AppKit kit, int count)
    {
        await using var cmd = Svc<NpgsqlDataSource>(kit).CreateCommand("""
            select w.id, a.text, w.indonesian from words w join word_answers a on a.word = w.id and a.is_primary
            where w.status = 'published' and not exists (select 1 from word_answers o where o.word <> w.id and replace(o.normalized, ' ', '') = replace(a.normalized, ' ', ''))
            order by w.external_id limit $1
            """);
        cmd.Parameters.Add(new NpgsqlParameter { Value = count });
        await using var r = await cmd.ExecuteReaderAsync();
        var words = new List<Word>();
        while (await r.ReadAsync()) words.Add(new Word(r.GetGuid(0), r.GetString(1), r.GetString(2)));
        return words;
    }

    private static async Task<Guid> Card(AppKit kit, Guid person, Guid word, string state = "learning", double stability = 1, DateTimeOffset? last = null)
    {
        var id = Guid.CreateVersion7();
        await Exec(kit, "insert into cards (id, user_id, word, due_at, reps, state, stability, last_review_at) values ($1, $2, $3, now(), 1, $4, $5, $6)",
            id, person, word, state, stability, (last ?? DateTimeOffset.UtcNow).ToUniversalTime());
        return id;
    }

    private static Task Review(AppKit kit, Guid person, Guid card, DateTimeOffset at, string given = "", bool correct = false, int ms = 0) =>
        Exec(kit, "insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, 'test')",
            Guid.CreateVersion7(), person, card, Guid.CreateVersion7(), (short)(correct ? 3 : 1), given, correct, ms, at.ToUniversalTime());

    [Fact]
    public async Task Without_an_answer_there_is_nothing()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Progress None", "viewer");

        var p = await Read(kit, session);

        Assert.Equal((0, (double?)null, 0d, 0), (p.WordsLearnt, p.Remembered, p.MinutesPerDay, p.DaysLearnt));
        Assert.Empty(p.Problems);
        Assert.Equal(Enumerable.Repeat(0d, 28), p.MinutesByDay);
        Assert.Equal(Enumerable.Repeat(0, 7), p.DueByDay);
        Assert.Equal((0, 0, 0), (p.Strength.Strong, p.Strength.Learning, p.Strength.Problem));
        Assert.True(p.Strength.New > 0);
    }

    [Fact]
    public async Task Marks_are_those_of_the_word_list_and_due_cards_fall_on_the_days_of_the_zone()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Due", "member");
        await Exec(kit, "insert into user_settings (user_id, key, value) values ($1, 'zone', to_jsonb($2::text))", person, "Europe/Berlin");
        var words = await Words(kit, 5);
        var now = new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero);
        var midnight = new DateTimeOffset(2026, 4, 10, 22, 0, 0, TimeSpan.Zero);      // the next midnight in Berlin
        // overdue, the last second of today, tomorrow, the last second of day 7, and day 8
        DateTimeOffset[] dues = [now.AddDays(-30), midnight.AddSeconds(-1), midnight, midnight.AddDays(6).AddSeconds(-1), midnight.AddDays(6)];
        for (var i = 0; i < words.Count; i++)
        {
            var card = await Card(kit, person, words[i].Id);
            await Exec(kit, "update cards set due_at = $2, reps = 5, stability = $3, lapses = $4 where id = $1", card, dues[i], i < 2 ? 10d : 1d, i == 4 ? 6 : 0);
        }

        var p = await Read(kit, session, now);

        Assert.Equal([2, 1, 0, 0, 0, 0, 1], p.DueByDay);
        Assert.Equal((2, 2, 1), (p.Strength.Strong, p.Strength.Learning, p.Strength.Problem));
        var published = (await Run(kit, session, Svc<ReadProgress>(kit), default(None))).Value.Strength;
        Assert.Equal(published.Strong + published.Learning + published.Problem + published.New, p.Strength.New + 5);
    }

    [Fact]
    public async Task Learnt_are_the_cards_in_review_and_remembered_is_the_mean_of_the_scheduler()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Learnt", "member");
        var words = await Words(kit, 2);
        var now = new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero);
        await Card(kit, person, words[0].Id, "review", 10, now.AddDays(-10));      // 0.9
        await Card(kit, person, words[1].Id, "learning", 1, now);                  // 1.0

        var p = await Read(kit, session, now);

        Assert.Equal(1, p.WordsLearnt);
        Assert.Equal(0.95, p.Remembered!.Value, 3);
    }

    [Fact]
    public async Task The_28_days_are_those_of_the_zone_of_the_person()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Days", "member");
        await Exec(kit, "insert into user_settings (user_id, key, value) values ($1, 'zone', to_jsonb($2::text))", person, "Europe/Berlin");
        var word = (await Words(kit, 1))[0];
        var card = await Card(kit, person, word.Id);
        var now = new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero);
        // 27 days back is 14 March, still winter time: the window starts 13 March 23:00 UTC
        var start = new DateTimeOffset(2026, 3, 13, 23, 0, 0, TimeSpan.Zero);
        await Review(kit, person, card, start.AddSeconds(-1), "x", ms: 600_000);
        await Review(kit, person, card, start, "x", ms: 840_000);
        await Review(kit, person, card, start.AddMinutes(1), "x");
        // 23:30 UTC on 1 April is 2 April in Berlin (summer time)
        await Review(kit, person, card, new DateTimeOffset(2026, 4, 1, 23, 30, 0, TimeSpan.Zero), "x");

        var p = await Read(kit, session, now);

        Assert.Equal(0.5, p.MinutesPerDay);
        Assert.Equal(2, p.DaysLearnt);
        // oldest first: 14 March is the first of the 28, 2 April the twentieth
        Assert.Equal((28, 14d, 0d), (p.MinutesByDay.Count, p.MinutesByDay[0], p.MinutesByDay[19]));
        var problem = Assert.Single(p.Problems);
        Assert.Equal((3, new DateOnly(2026, 4, 2)), (problem.Wrong, problem.LastWrong));
    }

    [Fact]
    public async Task Problem_words_name_the_word_they_were_confused_with_and_come_worst_first()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Confused", "member");
        var words = await Words(kit, 4);
        var (confused, other, once, rare) = (words[0], words[1], words[2], words[3]);
        var at = DateTimeOffset.UtcNow.AddMinutes(-5);
        var a = await Card(kit, person, confused.Id);
        // the answer of the other word twice (in two spellings the check takes as one), and something else twice as often that is no word
        foreach (var given in new[] { other.Answer, other.Answer.ToUpperInvariant() + "!", "qqq", "qqq", "qqq" }) await Review(kit, person, a, at, given);
        var b = await Card(kit, person, once.Id);
        foreach (var given in new[] { other.Answer, "", "" }) await Review(kit, person, b, at, given);
        var c = await Card(kit, person, rare.Id);
        foreach (var given in new[] { "x", "x" }) await Review(kit, person, c, at, given);
        await Review(kit, person, c, at, rare.Answer, correct: true);

        var problems = (await Read(kit, session)).Problems;

        Assert.Equal([confused.Id, once.Id], problems.Select(x => x.WordId));
        Assert.Equal((5, confused.Indonesian), (problems[0].Wrong, problems[0].Indonesian));
        Assert.Equal(other.Id, problems[0].ConfusedWith!.WordId);
        Assert.Null(problems[1].ConfusedWith);
    }

    [Fact]
    public async Task An_answer_taken_back_does_not_count()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Undo", "member");
        var word = (await Words(kit, 1))[0];
        var card = await Card(kit, person, word.Id);
        for (var i = 0; i < 2; i++) await Review(kit, person, card, DateTimeOffset.UtcNow.AddMinutes(-5), "x");
        await Exec(kit, "update cards set due_at = now() - interval '1 minute' where id = $1", card);
        var check = (await Run(kit, session, Svc<CheckAnswer>(kit), new CheckAnswerInput(word.Id, "zzzzzz", Guid.CreateVersion7(), 280_000))).Value;
        var with = await Read(kit, session);
        Assert.Equal((3, 0.2), (Assert.Single(with.Problems).Wrong, with.MinutesPerDay));

        await Run(kit, session, Svc<UndoReview>(kit), check.Id);

        var without = await Read(kit, session);
        Assert.Empty(without.Problems);
        Assert.Equal(0, without.MinutesPerDay);
    }

    [Fact]
    public async Task A_person_sees_nothing_of_another_person_by_the_service_or_the_tool()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, sessionA) = await kit.AddPersonAsync("Progress A", "member");
        var (b, sessionB) = await kit.AddPersonAsync("Progress B", "member");
        var word = (await Words(kit, 1))[0];
        var card = await Card(kit, a, word.Id, "review", 10);
        for (var i = 0; i < 3; i++) await Review(kit, a, card, DateTimeOffset.UtcNow.AddMinutes(-5), "x", ms: 600_000);

        var mine = await Read(kit, sessionA);
        Assert.Equal((1, 1, 1), (mine.WordsLearnt, mine.DaysLearnt, mine.Problems.Count));
        var theirs = await Read(kit, sessionB);
        Assert.Equal((0, (double?)null, 0d, 0, 0), (theirs.WordsLearnt, theirs.Remembered, theirs.MinutesPerDay, theirs.DaysLearnt, theirs.Problems.Count));

        var asA = await Ask(kit, a);
        Assert.Equal(word.Id, asA.GetProperty("problems")[0].GetProperty("wordId").GetGuid());
        Assert.Equal(1, asA.GetProperty("wordsLearnt").GetInt32());
        var asB = await Ask(kit, b);
        Assert.Equal(0, asB.GetProperty("wordsLearnt").GetInt32());
        Assert.Equal(0, asB.GetProperty("daysLearnt").GetInt32());
        Assert.Equal(0, asB.GetProperty("problems").GetArrayLength());
        Assert.DoesNotContain(word.Id.ToString(), asB.GetRawText());
    }

    [Fact]
    public async Task Many_reviews_take_two_trips_and_give_at_most_twenty_words()
    {
        await using var kit = await AppKit.StartAsync();
        var (person, session) = await kit.AddPersonAsync("Progress Many", "member");
        var words = await Words(kit, 40);
        foreach (var w in words) await Card(kit, person, w.Id);
        // 200 wrong answers per card, each text many times, so the confusions are looked up too
        await Exec(kit, """
            insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
            select gen_random_uuid(), c.user_id, c.id, gen_random_uuid(), 1, 'wrong ' || (n % 3), false, 1000, now() - make_interval(mins => n), 'test'
            from cards c cross join generate_series(1, 200) n where c.user_id = $1
            """, person);

        var (p, trips) = await Run(kit, session, Svc<ReadProgress>(kit), default(None));

        Assert.Equal(ReadProgress.MaxProblems, p.Problems.Count);
        Assert.All(p.Problems, x => Assert.Equal(200, x.Wrong));
        Assert.InRange(trips, 1, 2);
    }

    /// <summary>The page as the server writes it (nothing of a script runs here), inside its budget.</summary>
    private static async Task<string> Page(AppKit kit, string session)
    {
        using var response = await kit.Client.SendAsync(kit.Get("/progress", session));
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        var counts = response.Headers.GetValues("X-Base-Counts").Single();
        var budget = response.Headers.GetValues("X-Base-Budget").Single();
        foreach (var name in new[] { "calls", "trips" })
            Assert.True(Count(counts, name) <= Count(budget, name), $"{name}: {counts} over {budget}");
        var html = await response.Content.ReadAsStringAsync();
        Assert.True(Encoding.UTF8.GetByteCount(html) <= 100_000, $"{html.Length} characters of HTML");
        return html;
    }

    private static int Count(string header, string name) => int.Parse(Regex.Match(header, name + @"=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_page_shows_figures_charts_and_the_problem_words_without_script_and_nothing_of_another_person()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, sessionA) = await kit.AddPersonAsync("Progress Page A", "member");
        var (b, sessionB) = await kit.AddPersonAsync("Progress Page B", "member");
        var words = await Words(kit, 3);
        var (mine, other, theirs) = (words[0], words[1], words[2]);
        var at = DateTimeOffset.UtcNow.AddMinutes(-5);
        var cardA = await Card(kit, a, mine.Id, "review", 10);
        // the answer of another word twice, so the page also asks which word was meant (its fourth trip)
        foreach (var given in new[] { other.Answer, other.Answer, "x" }) await Review(kit, a, cardA, at, given, ms: 200_000);
        var cardB = await Card(kit, b, theirs.Id, "review", 10);
        for (var i = 0; i < 3; i++) await Review(kit, b, cardB, at, "x", ms: 200_000);

        var page = await Page(kit, sessionA);

        Assert.Contains("/words?panel=" + mine.Id, page);
        Assert.Contains(mine.Indonesian, page);
        Assert.Contains("table-panel", page);
        Assert.Contains("ch-bar", page);
        Assert.Contains("ch-bars-h", page);
        Assert.Contains("href=\"/learn\"", page);
        Assert.DoesNotContain(theirs.Id.ToString(), page);
        var seenByB = await Page(kit, sessionB);
        Assert.Contains("/words?panel=" + theirs.Id, seenByB);
        Assert.DoesNotContain(mine.Id.ToString(), seenByB);
    }

    [Fact]
    public async Task Without_an_answer_the_page_is_the_empty_state_with_the_way_to_learn()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Progress Page None", "member");

        var page = await Page(kit, session);

        Assert.Contains("class=\"empty\"", page);
        Assert.Contains("href=\"/learn\"", page);
        Assert.DoesNotContain("table-panel", page);
        Assert.DoesNotContain("ch-body", page);
    }

    /// <summary><c>read_progress</c> through the tool door with an access token of the person.</summary>
    private static async Task<JsonElement> Ask(AppKit kit, Guid person)
    {
        await using var tx = await SqlTx.BeginAsync(Svc<NpgsqlDataSource>(kit), CancellationToken.None);
        var made = await Svc<AccessTokenStore>(kit).CreateAsync(tx, person, person, "test", 1, readOnly: false, DateTimeOffset.UtcNow, CancellationToken.None);
        await tx.CommitAsync(CancellationToken.None);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp/v1")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = "read_progress", arguments = new { } } }), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", made!.Token);
        using var response = await kit.Client.SendAsync(request);
        var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());
        return JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement.Clone();
    }
}
