using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>
/// The learn page against the app in memory, used as a browser without script uses it: the page is read, its hidden fields are posted back with a button (token and origin).
/// The words of a span and the card itself are base's and are tested there (LearnCardTests).
/// </summary>
public class LearnPageTests
{
    private const string Word = "zzsolusi";        // stands nowhere else on a page

    private static async Task<string> GetAsync(AppKit kit, string session) =>
        await (await kit.Client.SendAsync(kit.Get("/learn", session))).Content.ReadAsStringAsync();

    private static async Task<HttpResponseMessage> PostAsync(AppKit kit, string session, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var request = kit.Get("/learn", session);
        request.Method = HttpMethod.Post;
        request.Headers.Add("Origin", "http://localhost");
        request.Content = new FormUrlEncodedContent(fields);
        return await kit.Client.SendAsync(request);
    }

    /// <summary>The hidden fields of the form with this id, the token among them, as a browser sends them.</summary>
    private static Dictionary<string, string> Hidden(string html, string formId)
    {
        var form = Regex.Matches(html, "<form\\b.*?</form>", RegexOptions.Singleline).Select(m => m.Value).Single(f => f.Contains($"id=\"{formId}\""));
        return Regex.Matches(form, "<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\"").ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value));
    }

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<string> Text(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        return Convert.ToString(await cmd.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)!;
    }

    /// <summary>A word of the test with a strong card (so it is typed) that is long overdue for each of these people, so it comes first.</summary>
    private static async Task<Guid> StrongCard(AppKit kit, params Guid[] people)
    {
        var word = Guid.CreateVersion7();
        await Exec(kit, "insert into words (id, external_id, indonesian, german, part_of_speech, difficulty, source, status) values ($1, 'a-test-page', $2, 'die Probe', 'noun', 1, 'kata-starter', 'published')", word, Word);
        await Exec(kit, "insert into word_answers (word, text, normalized, is_primary) values ($1, $2, $2, true)", word, Word);
        foreach (var person in people)
            await Exec(kit, "insert into cards (id, user_id, word, due_at, reps, stability, difficulty, last_review_at) values ($1, $2, $3, now() - interval '400 days', 6, 30, 5, now() - interval '430 days')", Guid.CreateVersion7(), person, word);
        return word;
    }

    private static Task<string> Card(AppKit kit, Guid person, Guid word) =>
        Text(kit, "select concat_ws('|', difficulty, stability, due_at, reps, lapses, state, last_review_at) from cards where user_id = $1 and word = $2", person, word);

    private static Task<string> Reviews(AppKit kit, Guid person) => Text(kit, "select count(*) from reviews where user_id = $1", person);

    [Fact]
    public async Task The_question_holds_neither_the_answer_nor_a_rating()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Page", "admin");
        await StrongCard(kit, id);

        var html = await GetAsync(kit, token);
        Assert.Contains("die Probe", html);
        Assert.Contains("name=\"given\"", html);
        Assert.DoesNotContain(Word, html);
        Assert.DoesNotContain("name=\"rating\"", html);
        Assert.DoesNotContain("learn-back", html);
    }

    [Fact]
    public async Task Learning_works_with_plain_forms_a_repeated_rating_counts_once_and_another_person_is_untouched()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, tokenA) = await kit.AddPersonAsync("Learner A", "admin");
        var (b, _) = await kit.AddPersonAsync("Learner B", "admin");
        var word = await StrongCard(kit, a, b);
        var cardOfB = await Card(kit, b, word);

        var check = Hidden(await GetAsync(kit, tokenA), "learn-q");
        check["given"] = Word;
        var result = await (await PostAsync(kit, tokenA, check)).Content.ReadAsStringAsync();
        Assert.Contains(Word, result);
        foreach (var value in new[] { "hard", "good", "easy" }) Assert.Contains($"name=\"rating\" value=\"{value}\"", result);
        Assert.Equal("0", await Reviews(kit, a));                          // a right answer writes nothing until it is rated

        var rate = Hidden(result, "learn-r");
        rate["rating"] = "good";
        var first = await PostAsync(kit, tokenA, rate);
        Assert.Equal("/learn", first.Headers.Location?.ToString());
        var cardOfA = await Card(kit, a, word);
        rate["rating"] = "easy";                                             // the same event again, with another rating
        var again = await PostAsync(kit, tokenA, rate);
        Assert.Equal("/learn", again.Headers.Location?.ToString());
        Assert.Equal("1", await Reviews(kit, a));
        Assert.Equal(cardOfA, await Card(kit, a, word));

        Assert.Equal("0", await Reviews(kit, b));
        Assert.Equal(cardOfB, await Card(kit, b, word));
    }
}
