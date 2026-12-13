using Kata.Logic.Lessons;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>The lesson files: they parse, every step is safe (the answer is not visible beforehand) and every word is a starter word.</summary>
public class LessonFileTests
{
    [Fact]
    public void The_three_lessons_parse_in_their_order()
    {
        Assert.Equal(["aussprache", "zahlen", "begruessung"], LessonLibrary.Lessons.Select(l => l.Slug));
        Assert.All(LessonLibrary.Lessons, l =>
        {
            Assert.Equal($"lesson.{l.Slug}.title", l.TitleKey);
            Assert.InRange(l.Minutes, 1, 10);
            Assert.NotEmpty(l.Steps);
            Assert.Contains(l.Steps, s => s.Kind == LessonStep.See);
            Assert.Contains(l.Steps, s => s.IsQuestion);
        });
    }

    [Fact]
    public void Every_step_is_safe()
    {
        foreach (var lesson in LessonLibrary.Lessons)
            for (var i = 0; i < lesson.Steps.Count; i++)
            {
                var step = lesson.Steps[i];
                Assert.Contains(step.Kind, new[] { "see", "hear", "choose", "type" });
                if (step.Kind == LessonStep.See) { Assert.NotEmpty(step.Words!); Assert.NotNull(step.NoteKey); }
                else
                {
                    Assert.False(string.IsNullOrWhiteSpace(step.Id) || string.IsNullOrWhiteSpace(step.De), $"{lesson.Slug} step {i}");
                    if (step.Kind != LessonStep.Type) Assert.Equal(3, step.Distractors!.Count);
                    var safe = Kata.Logic.Learning.ExerciseSafety.Validate(step.ToTask(lesson.Slug));
                    Assert.True(safe.IsSafe, $"{lesson.Slug} step {i}: {string.Join(", ", safe.Errors)}");
                }
                if (step.Kind == LessonStep.See)
                    foreach (var w in step.Words!)
                    {
                        var task = new LessonStep("see", step.NoteKey, [w], null, null, null).ToTask(lesson.Slug);
                        Assert.True(Kata.Logic.Learning.ExerciseSafety.Validate(task).IsSafe, $"{lesson.Slug} step {i} {w.Id}");
                    }
            }
    }

    [Fact]
    public void The_four_choices_are_stable_hold_the_right_answer_and_show_no_pattern()
    {
        var places = new List<int>();
        foreach (var lesson in LessonLibrary.Lessons)
            foreach (var step in lesson.Steps.Where(s => s.Kind is LessonStep.Hear or LessonStep.Choose))
            {
                var options = step.Options(lesson.Slug);
                Assert.Equal(options, step.Options(lesson.Slug));                 // the same on every request
                Assert.Equal(4, options.Distinct().Count());
                Assert.Contains(step.De!, options);
                places.Add(options.ToList().IndexOf(step.De!));
            }
        Assert.True(places.Distinct().Count() >= 3, "the right answer stands at (almost) the same place in every step");
    }

    [Fact]
    public void Every_word_is_a_word_of_the_starter_pack_with_its_german_meaning()
    {
        var (manifest, parts) = StarterPackTests.Files();
        var pack = Kata.Words.StarterPackReader.Read(manifest, parts);
        var german = pack.Entries.ToDictionary(e => e.Lemma, e => e.German);
        var germanWords = pack.Entries.Select(e => e.German).ToHashSet();
        var free = 0;
        foreach (var lesson in LessonLibrary.Lessons)
        {
            var words = lesson.Steps.SelectMany(s => s.Words ?? [new LessonWord(s.Id ?? "", s.De ?? "")]);
            foreach (var w in words)
            {
                if (w.Free) { free++; continue; }
                Assert.True(german.TryGetValue(w.Id, out var de), $"{lesson.Slug}: {w.Id} is not a starter word");
                Assert.Equal(de, w.De);
            }
            foreach (var d in lesson.Steps.SelectMany(s => s.Distractors ?? []))
                Assert.True(germanWords.Contains(d), $"{lesson.Slug}: the choice '{d}' is no starter meaning");
        }
        Assert.InRange(free, 1, 6);          // only a few texts (the sound sy, baik) stand outside the starter words
    }

    [Fact]
    public void A_wrong_file_is_named()
    {
        var e = Assert.Throws<InvalidDataException>(() => LessonLibrary.Parse("{ not json", "x.json"));
        Assert.Contains("x.json", e.Message);
    }
}

/// <summary>The lesson page and the two services behind it, against the app in memory: a lesson is walked with real posts (token and origin), done twice is one row, one person cannot mark for another.</summary>
public class LessonPageTests
{
    private static readonly System.Text.RegularExpressions.Regex Token = new("name=\"_token\" value=\"([^\"]+)\"");

    private static async Task<string> GetAsync(AppKit kit, string url, string session) => await (await kit.Client.SendAsync(kit.Get(url, session))).Content.ReadAsStringAsync();

    private static async Task<string> PostAsync(AppKit kit, string url, string session, params (string, string)[] fields)
    {
        var token = Token.Match(await GetAsync(kit, url, session)).Groups[1].Value;
        var request = kit.Get(url, session);
        request.Method = HttpMethod.Post;
        request.Headers.Add("Origin", "http://localhost");
        request.Content = new FormUrlEncodedContent([new("_token", token), .. fields.Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2))]);
        var response = await kit.Client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private static async Task<long> RowsAsync(AppKit kit, Guid person)
    {
        var db = kit.App.Services.GetRequiredService<NpgsqlDataSource>();
        await using var cmd = db.CreateCommand("select count(*) from lesson_done where user_id = $1");
        cmd.Parameters.Add(new NpgsqlParameter { Value = person });
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    /// <summary>Walks every step of a lesson with the right answers; returns the page after the last post.</summary>
    private static async Task<string> WalkAsync(AppKit kit, string slug, string session, params (string, string)[] extra)
    {
        var lesson = LessonLibrary.Find(slug)!;
        var html = "";
        for (var i = 0; i < lesson.Steps.Count; i++)
        {
            var s = lesson.Steps[i];
            var leave = ("next", i.ToString());
            if (s.IsQuestion)
            {
                // a choice button posts "step:place", the check button of a typed answer posts the step and the typed text
                html = s.Kind == LessonStep.Type
                    ? await PostAsync(kit, "/lessons/" + slug, session, [("step", i.ToString()), ("answer", s.Id!.ToUpperInvariant() + " "), .. extra])
                    : await PostAsync(kit, "/lessons/" + slug, session, [("step", i + ":" + s.Options(slug).ToList().IndexOf(s.De!)), .. extra]);
                Assert.Contains("Richtig.", html);       // a typed answer in capitals with a space is right through AnswerCheck
            }
            html = await PostAsync(kit, "/lessons/" + slug, session, [leave, .. extra]);
        }
        return html;
    }

    [Fact]
    public async Task Every_lesson_is_walked_step_by_step_and_written_once_as_done_even_when_walked_twice()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, session) = await kit.AddPersonAsync("Lesson Learner", "member");
        foreach (var slug in LessonLibrary.Order)
        {
            var first = await GetAsync(kit, "/lessons/" + slug, session);
            Assert.Contains("Schritt 1 von", first);
            var done = await WalkAsync(kit, slug, session);
            Assert.Contains("Lektion geschafft", done);
            Assert.Contains("href=\"/\"", done);
        }
        Assert.Equal(3, await RowsAsync(kit, id));
        await WalkAsync(kit, "zahlen", session);           // the same lesson again: MarkLessonDone is idempotent
        Assert.Equal(3, await RowsAsync(kit, id));
    }

    [Fact]
    public async Task One_person_cannot_mark_a_lesson_for_another()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, _) = await kit.AddPersonAsync("Learner A", "member");
        var (b, sessionB) = await kit.AddPersonAsync("Learner B", "member");
        // B walks the lesson and tries to name A in the post: the service takes the caller only
        await WalkAsync(kit, "zahlen", sessionB, ("person", a.ToString()), ("user_id", a.ToString()));
        Assert.Equal(0, await RowsAsync(kit, a));
        Assert.Equal(1, await RowsAsync(kit, b));
        Assert.DoesNotContain(typeof(Kata.Lessons.MarkLesson).GetProperties(), p => p.Name.Contains("Person", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("User", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_step_number_outside_the_lesson_marks_nothing()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, session) = await kit.AddPersonAsync("Lesson Skipper", "member");
        var count = LessonLibrary.Find("zahlen")!.Steps.Count;
        foreach (var next in new[] { "999", count.ToString(), "-1", "x" })
        {
            var html = await PostAsync(kit, "/lessons/zahlen", session, ("next", next));
            Assert.DoesNotContain("Lektion geschafft", html);
        }
        Assert.Equal(0, await RowsAsync(kit, id));
        // the real last step leaves the lesson and marks it
        Assert.Contains("Lektion geschafft", await PostAsync(kit, "/lessons/zahlen", session, ("next", (count - 1).ToString())));
        Assert.Equal(1, await RowsAsync(kit, id));
    }

    [Fact]
    public async Task A_wrong_choice_and_a_near_miss_are_not_right_and_an_unknown_lesson_is_not_found()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, session) = await kit.AddPersonAsync("Lesson Reader", "member");
        var lesson = LessonLibrary.Find("zahlen")!;
        var choose = lesson.Steps.Select((s, i) => (s, i)).First(x => x.s.Kind == LessonStep.Choose);
        var wrong = await PostAsync(kit, "/lessons/zahlen", session, ("step", choose.i + ":" + (choose.s.Options("zahlen").ToList().IndexOf(choose.s.De!) + 1) % 4));
        Assert.Contains("Nicht ganz", wrong);
        var typed = lesson.Steps.Select((s, i) => (s, i)).First(x => x.s.Kind == LessonStep.Type);
        var near = await PostAsync(kit, "/lessons/zahlen", session, ("step", typed.i.ToString()), ("answer", typed.s.Id![..^1]));
        Assert.Contains("Fast richtig", near);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await kit.Client.SendAsync(kit.Get("/lessons/gibt-es-nicht", session))).StatusCode);
    }
}
