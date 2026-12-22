using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>Heute against the app in memory: the big card as one link, the page without words, the reader, the estimate, and one person never sees the learning of another.</summary>
public class TodayPageTests
{
    private static async Task<string> GetAsync(AppKit kit, string session)
    {
        var response = await kit.Client.SendAsync(kit.Get("/", session));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>One card of the person (a starter word, not due for a long time) and an answer to it, some days ago and taking this long.</summary>
    private static async Task Answered(AppKit kit, Guid person, int daysAgo, int ms)
    {
        var card = Guid.CreateVersion7();
        await Exec(kit, "insert into cards (id, user_id, word, due_at, state) select $1, $2, w.id, now() + interval '30 days', 'review' from words w where not exists (select 1 from cards c where c.user_id = $2 and c.word = w.id) order by w.external_id limit 1", card, person);
        await Exec(kit, "insert into reviews (id, user_id, card, client_event_id, rating, correct, ms, reviewed_at, scheduler) values ($1, $2, $3, $1, 3, true, $4, now() - make_interval(days => $5), 'fsrs')", Guid.CreateVersion7(), person, card, ms, daysAgo);
    }

    private static readonly Regex CardToLearn = new("<a class=\"row wrap\" href=\"/learn\"");

    [Fact]
    public async Task With_words_the_card_is_the_one_link_to_learn_and_the_action_stands_in_the_page_actions()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner One", "member");
        var html = await GetAsync(kit, session);
        Assert.Single(CardToLearn.Matches(html));
        Assert.Contains("Heute dran", html);
        Assert.Contains("0 fällig · 10 neu · etwa 3 Minuten", html);       // no answers yet: 20 seconds a word
        Assert.Contains("0 von 10 Minuten", html);
        Assert.Contains("top-main", html);
        foreach (var slug in new[] { "aussprache", "zahlen", "begruessung" }) Assert.Contains($"href=\"/lessons/{slug}\"", html);
        Assert.Contains("satu, dua, tiga", html);
    }

    [Fact]
    public async Task The_minutes_come_from_the_median_of_the_persons_own_answers()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, session) = await kit.AddPersonAsync("Learner Slow", "member");
        foreach (var ms in new[] { 50_000, 60_000, 900_000 }) await Answered(kit, id, 40, ms);
        Assert.Contains("10 neu · etwa 10 Minuten", await GetAsync(kit, session));
    }

    [Fact]
    public async Task Without_words_there_is_no_link_to_learn()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner Done", "member");
        await Exec(kit, "update words set status = 'retired'");
        var html = await GetAsync(kit, session);
        Assert.Contains("Für heute ist alles geschafft", html);
        Assert.Empty(CardToLearn.Matches(html));
        Assert.DoesNotContain("top-main", html);
        Assert.Contains("0 von 10 Minuten", html);
    }

    [Fact]
    public async Task A_reader_is_led_to_the_word_list()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Reader", "viewer");
        var html = await GetAsync(kit, session);
        Assert.Contains("<a class=\"row wrap\" href=\"/words\"", html);
        Assert.Empty(CardToLearn.Matches(html));
        Assert.Contains("Zu den Wörtern", html);
    }

    [Fact]
    public async Task One_person_never_sees_the_learning_of_another()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, sessionA) = await kit.AddPersonAsync("Learner A", "member");
        var (_, sessionB) = await kit.AddPersonAsync("Learner B", "member");
        await Answered(kit, a, 0, 120_000);
        var pageA = await GetAsync(kit, sessionA);
        var pageB = await GetAsync(kit, sessionB);
        Assert.Contains("2 von 10 Minuten", pageA);
        Assert.Contains("9 neu · etwa 18 Minuten", pageA);       // one of the ten is taken today, and A's own answer time
        Assert.Contains("0 von 10 Minuten", pageB);
        Assert.Contains("10 neu · etwa 3 Minuten", pageB);
    }
}
