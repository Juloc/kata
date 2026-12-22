using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>The widget "Heute dran" (SHELL-04): told in /api/about, its two sizes with words and without, the reader, one person's numbers only, an unknown size and the part's budget.</summary>
public class TodayWidgetTests
{
    private static async Task<(HttpResponseMessage Response, string Html)> AskAsync(AppKit kit, string session, string size)
    {
        var request = kit.Get("/widgets/today?size=" + size, session);
        request.Headers.Add("Accept", "text/html");
        var response = await kit.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (response, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    private static async Task<string> WidgetAsync(AppKit kit, string session, string size) => (await AskAsync(kit, session, size)).Html;

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    private static readonly Regex LinkToLearn = new("<a class=\"wg-link\" href=\"/learn\" target=\"_blank\"");
    private static readonly Regex LinkToWords = new("<a class=\"wg-link\" href=\"/words\" target=\"_blank\"");

    [Fact]
    public async Task The_widget_is_listed_in_about_with_its_two_sizes_and_both_names()
    {
        await using var kit = await AppKit.StartAsync();
        var about = JsonDocument.Parse(await kit.Client.GetStringAsync("/api/about")).RootElement;
        var w = Assert.Single(about.GetProperty("widgets").EnumerateArray());
        Assert.Equal("today", w.GetProperty("id").GetString());
        Assert.Equal("/widgets/today", w.GetProperty("path").GetString());
        Assert.Equal(["1x1", "2x1"], w.GetProperty("sizes").EnumerateArray().Select(s => s.GetString()));
        Assert.Equal("Heute dran", w.GetProperty("name").GetProperty("de").GetString());
        Assert.Equal("Due today", w.GetProperty("name").GetProperty("en").GetString());
        Assert.False(w.TryGetProperty("permission", out _));
    }

    [Fact]
    public async Task With_words_the_small_size_shows_the_number_and_the_wide_one_the_split_and_the_goal()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner One", "member");
        var small = await WidgetAsync(kit, session, "1x1");
        Assert.Contains("wg-s-1x1", small);
        Assert.Contains("<b>10</b><span>Wörter</span>", small);
        Assert.DoesNotContain("class=\"dial", small);
        Assert.Single(LinkToLearn.Matches(small));
        var wide = await WidgetAsync(kit, session, "2x1");
        Assert.Contains("wg-s-2x1", wide);
        Assert.Contains("<b>10</b><span>0 fällig · 10 neu · etwa 3 Minuten</span>", wide);
        Assert.Contains("Tagesziel: 0 von 10 Minuten", wide);
        Assert.Single(LinkToLearn.Matches(wide));
    }

    [Fact]
    public async Task With_nothing_due_both_sizes_say_that_all_is_learnt()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner Done", "member");
        await Exec(kit, "update words set status = 'retired'");
        foreach (var size in new[] { "1x1", "2x1" })
        {
            var html = await WidgetAsync(kit, session, size);
            Assert.Contains("Alles gelernt", html);
            Assert.DoesNotContain("<b>0</b>", html);
            Assert.Single(LinkToLearn.Matches(html));
        }
    }

    [Fact]
    public async Task A_reader_is_led_to_the_word_list()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Reader", "viewer");
        foreach (var size in new[] { "1x1", "2x1" })
        {
            var html = await WidgetAsync(kit, session, size);
            Assert.Single(LinkToWords.Matches(html));
            Assert.Empty(LinkToLearn.Matches(html));
        }
    }

    [Fact]
    public async Task One_persons_numbers_never_show_anothers()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, sessionA) = await kit.AddPersonAsync("Learner A", "member");
        var (_, sessionB) = await kit.AddPersonAsync("Learner B", "member");
        await Exec(kit, "insert into cards (id, user_id, word, due_at, state) select gen_random_uuid(), $1, id, now() - interval '1 day', 'review' from words order by external_id limit 3", a);
        Assert.Contains("<b>13</b>", await WidgetAsync(kit, sessionA, "1x1"));
        Assert.Contains("3 fällig · 10 neu", await WidgetAsync(kit, sessionA, "2x1"));
        Assert.Contains("<b>10</b>", await WidgetAsync(kit, sessionB, "1x1"));
        Assert.Contains("0 fällig · 10 neu", await WidgetAsync(kit, sessionB, "2x1"));
    }

    [Fact]
    public async Task An_unknown_size_or_one_it_does_not_offer_is_the_small_one()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner Size", "member");
        foreach (var size in new[] { "2x2", "9x9", "" })
            Assert.Contains("wg-s-1x1", await WidgetAsync(kit, session, size));
    }

    [Fact]
    public async Task The_widget_keeps_the_budget_of_a_part()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Learner Budget", "member");
        foreach (var size in new[] { "1x1", "2x1" })
        {
            var (response, _) = await AskAsync(kit, session, size);
            var counts = Regex.Match(response.Headers.GetValues("X-Base-Counts").Single(), @"calls=(\d+), trips=(\d+), statements=(\d+), bytes=(\d+)");
            Assert.True(counts.Success);
            Assert.True(int.Parse(counts.Groups[1].Value) <= 1, "calls: " + counts.Groups[1].Value);
            Assert.True(int.Parse(counts.Groups[2].Value) <= 3, "trips: " + counts.Groups[2].Value);
            Assert.True(int.Parse(counts.Groups[4].Value) <= 100_000, "bytes: " + counts.Groups[4].Value);
        }
    }
}
