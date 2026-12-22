using System.Net;
using System.Text.RegularExpressions;
using Base.Core;
using Base.Service;
using Kata.Learning;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>
/// The word list as a browser without script sees it: the details of a row are written open on the page by its address, the chevron is a plain link, the search and the sort stay in the
/// address, the part answers the details alone, and one person never sees another's answers.
/// </summary>
public class WordsPageTests
{
    private static async Task<string> GetAsync(AppKit kit, string session, string url)
    {
        using var response = await kit.Client.SendAsync(kit.Get(url, session));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> FirstWord(AppKit kit)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select id from words order by indonesian, id limit 1");
        return (Guid)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task The_address_opens_the_row_on_the_page_and_the_chevrons_are_links()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("reader", "member");
        var id = await FirstWord(kit);

        var closed = await GetAsync(kit, token, "/words");
        Assert.DoesNotContain("id=\"u-", closed);
        Assert.Contains($"href=\"/words?panel={id}\"", closed);      // the way without script

        using var response = await kit.Client.SendAsync(kit.Get($"/words?panel={id}", token));
        var counts = response.Headers.GetValues("X-Base-Counts").Single();
        Assert.True(int.Parse(Regex.Match(counts, @"calls=(\d+)").Groups[1].Value) <= 3, counts);
        Assert.True(int.Parse(Regex.Match(counts, @"trips=(\d+)").Groups[1].Value) <= 3, counts);
        Assert.True(int.Parse(Regex.Match(counts, @"bytes=(\d+)").Groups[1].Value) <= 100_000, counts);
        var open = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains($"id=\"u-{id}\"", open);
        Assert.Contains("class=\"facts\"", open);
        Assert.DoesNotContain("b-panel", open);
    }

    [Fact]
    public async Task The_part_answers_the_details_alone()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("reader", "member");
        var part = await GetAsync(kit, token, $"/words/{await FirstWord(kit)}/panel");
        Assert.Contains("class=\"facts\"", part);
        Assert.DoesNotContain("<table", part);
        Assert.DoesNotContain("<html", part);
        Assert.DoesNotContain("<aside", part);
    }

    [Fact]
    public async Task The_search_and_the_sort_stay_in_the_address_of_the_chevrons()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("reader", "member");

        var list = await GetAsync(kit, token, "/words?q=air&sort=german&dir=desc");
        var first = Regex.Match(list, "href=\"/words\\?q=air&sort=german&dir=desc&panel=([0-9a-f-]{36})\"");
        Assert.True(first.Success);

        var open = await GetAsync(kit, token, "/words?q=air&sort=german&dir=desc&panel=" + first.Groups[1].Value);
        Assert.Contains($"id=\"u-{first.Groups[1].Value}\"", open);
        Assert.Contains("href=\"/words?q=air&sort=german&dir=desc\"", open);      // the open chevron closes and keeps them
    }

    [Fact]
    public async Task Another_person_never_sees_the_answers_of_the_first()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, tokenA) = await kit.AddPersonAsync("Learner A", "admin");
        var (_, tokenB) = await kit.AddPersonAsync("Learner B", "admin");
        var id = await FirstWord(kit);

        await using (var scope = kit.App.Services.CreateAsyncScope())
        {
            var request = scope.ServiceProvider.GetRequiredService<RequestScope>();
            await request.ResolveCallerAsync(tokenA, CancellationToken.None);
            var wrong = await request.Run(kit.App.Services.GetRequiredService<CheckAnswer>(), new CheckAnswerInput(id, "zzzzzz", Guid.CreateVersion7()), CancellationToken.None);
            Assert.True(wrong.Ok);
        }

        foreach (var url in new[] { $"/words?panel={id}", $"/words/{id}/panel" })
        {
            var a = await GetAsync(kit, tokenA, url);
            var b = await GetAsync(kit, tokenB, url);
            Assert.Contains("0 richtig, 1 falsch", a);
            Assert.DoesNotContain("richtig, 1 falsch", b);
            Assert.Contains("Noch keine", b);
        }
    }
}
