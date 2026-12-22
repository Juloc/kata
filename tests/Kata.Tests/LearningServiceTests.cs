using Base.Core;
using Base.Service;
using Kata.Learning;
using Kata.Logic.Learning;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kata.Tests;

/// <summary>The services of a learning session against a real database (BASE_TEST_DB), called as a signed-in person, without any page.</summary>
public class LearningServiceTests
{
    private static async Task<Result<TOut>> As<TIn, TOut>(AppKit kit, string token, Service<TIn, TOut> service, TIn input)
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var request = scope.ServiceProvider.GetRequiredService<RequestScope>();
        await request.ResolveCallerAsync(token, CancellationToken.None);
        return await request.Run(service, input, CancellationToken.None);
    }

    private static T Svc<T>(AppKit kit) where T : notnull => kit.App.Services.GetRequiredService<T>();

    private static async Task<long> Count(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static async Task Exec(AppKit kit, string sql, params object[] args)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a });
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>A word with its primary answer.</summary>
    private static async Task<(Guid Id, string Answer)> AWord(AppKit kit)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "select w.id, a.text from words w join word_answers a on a.word = w.id and a.is_primary where w.status = 'published' order by w.external_id limit 1");
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return (r.GetGuid(0), r.GetString(1));
    }

    [Fact]
    public async Task The_same_client_event_id_twice_writes_one_review()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner One", "admin");
        var (word, answer) = await AWord(kit);
        var e = Guid.CreateVersion7();

        var first = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Good));
        var again = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Easy));
        Assert.True(first.Ok && again.Ok);
        Assert.False(first.Value.Repeated);
        Assert.True(again.Value.Repeated);
        Assert.Equal(Rating.Good, again.Value.Rating);                       // the first result, not the second rating
        Assert.Equal(first.Value.Due, again.Value.Due);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));
        Assert.Equal(1, await Count(kit, "select reps from cards where user_id = $1", id));
        Assert.Equal(Fsrs.Version, await Scheduler(kit, id));

        // a wrong answer sent twice is one review too (the card is made due first: a card that is not due is refused)
        await Exec(kit, "update cards set due_at = now() - interval '1 minute' where user_id = $1", id);
        var w = Guid.CreateVersion7();
        var check = new CheckAnswerInput(word, "zzzzzz", w);
        await As(kit, token, Svc<CheckAnswer>(kit), check);
        var second = await As(kit, token, Svc<CheckAnswer>(kit), check);
        Assert.True(second.Ok);
        Assert.Equal(2, await Count(kit, "select count(*) from reviews where user_id = $1", id));
        Assert.Equal(2, await Count(kit, "select reps from cards where user_id = $1", id));
    }

    private static async Task<string> Scheduler(AppKit kit, Guid id)
    {
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select scheduler from reviews where user_id = $1 limit 1");
        cmd.Parameters.Add(new NpgsqlParameter { Value = id });
        return (string)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task A_person_never_reads_or_rates_the_card_of_another_person()
    {
        await using var kit = await AppKit.StartAsync();
        var (a, tokenA) = await kit.AddPersonAsync("Learner A", "admin");
        var (b, tokenB) = await kit.AddPersonAsync("Learner B", "admin");
        var (word, answer) = await AWord(kit);
        var e = Guid.CreateVersion7();
        Assert.True((await As(kit, tokenA, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Easy))).Ok);
        var cardA = await Count(kit, "select reps from cards where user_id = $1", a);

        // B uses the event id of A: it is B's own id space, so B gets a review of B's own card and A's card stays as it was
        var rated = await As(kit, tokenB, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Hard));
        Assert.True(rated.Ok);
        Assert.False(rated.Value.Repeated);
        Assert.Equal(cardA, await Count(kit, "select reps from cards where user_id = $1", a));
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", a));
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", b));
        Assert.Equal(2, await Count(kit, "select count(*) from cards where user_id in ($1, $2)", a, b));

        // B sees nothing of A's learning: today's numbers count only B's reviews
        var today = await As(kit, tokenB, Svc<ReadToday>(kit), default(None));
        Assert.Equal(1, today.Value.DoneToday);

        // a word that does not exist is NotFound, and a person without a session is refused
        var missing = await As(kit, tokenA, Svc<RateCard>(kit), new RateCardInput(Guid.NewGuid(), Guid.CreateVersion7(), "x", Rating.Good));
        Assert.Equal(ErrorKind.NotFound, missing.Error!.Kind);
        var nobody = await As(kit, "no-such-session", Svc<NextCard>(kit), default(None));
        Assert.Equal(ErrorKind.Unauthorized, nobody.Error!.Kind);
    }

    [Fact]
    public async Task A_wrong_answer_is_rated_Again_automatically()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Wrong", "admin");
        var (word, answer) = await AWord(kit);

        var wrong = await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(word, "zzzzzz", Guid.CreateVersion7(), 1200));
        Assert.True(wrong.Ok);
        Assert.False(wrong.Value.Correct);
        Assert.True(wrong.Value.RatedAgain);
        Assert.Equal(answer, wrong.Value.PrimaryAnswer);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1 and rating = 1 and not correct", id));

        // a right answer writes nothing until it is rated
        var right = await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(word, answer.ToUpperInvariant(), Guid.CreateVersion7()));
        Assert.True(right.Value.Correct);
        Assert.False(right.Value.RatedAgain);
        Assert.True(right.Value.HardDue < right.Value.GoodDue && right.Value.GoodDue < right.Value.EasyDue);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));

        // a wrong answer cannot be rated better than Again, whatever the page sends (the card is due again first)
        await Exec(kit, "update cards set due_at = now() - interval '1 minute' where user_id = $1", id);
        var forced = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), "zzzzzz", Rating.Easy));
        Assert.Equal(Rating.Again, forced.Value.Rating);
        Assert.False(forced.Value.Correct);

        // Again is not a rating a person can choose
        var again = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Again));
        Assert.Contains("rating", again.Error!.Fields!.Keys);
    }

    [Fact]
    public async Task A_new_card_is_chosen_from_four_and_a_strong_card_is_typed()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Mode", "admin");

        var first = await As(kit, token, Svc<NextCard>(kit), default(None));
        Assert.True(first.Ok && !first.Value.Done);
        var card = first.Value.Card!;
        Assert.True(card.IsNew);
        Assert.Equal(ResponseMode.MultipleChoice, card.Mode);
        Assert.Equal(4, card.Options.Count);
        Assert.Equal(4, card.Options.Distinct().Count());
        Assert.NotEqual(Guid.Empty, card.ClientEventId);

        // the answer of the card is one of the four, and no accepted answer of the word is a second one
        var check = await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(card.WordId, "zzzzzz", Guid.CreateVersion7()));
        Assert.Contains(check.Value.PrimaryAnswer, card.Options);
        await using (var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select text from word_answers where word = $1 and not is_primary"))
        {
            cmd.Parameters.Add(new NpgsqlParameter { Value = card.WordId });
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) Assert.DoesNotContain(r.GetString(0), card.Options);
        }

        // the card becomes strong and due: now it is typed
        await Exec(kit, "update cards set reps = 6, stability = 30, due_at = now() - interval '2 days' where user_id = $1", id);
        var strong = await As(kit, token, Svc<NextCard>(kit), default(None));
        Assert.Equal(card.WordId, strong.Value.Card!.WordId);
        Assert.Equal(ResponseMode.Typed, strong.Value.Card.Mode);
        Assert.Empty(strong.Value.Card.Options);
        Assert.False(strong.Value.Card.IsNew);
    }

    [Fact]
    public async Task The_daily_limit_of_new_words_ends_the_session()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("Learner Limit", "admin");
        Assert.True((await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(NewPerDay: 1))).Ok);
        var today = await As(kit, token, Svc<ReadToday>(kit), default(None));
        Assert.Equal(1, today.Value.New);
        Assert.Equal(0, today.Value.Due);
        var card = (await As(kit, token, Svc<NextCard>(kit), default(None))).Value.Card!;
        await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(card.WordId, "zzzzzz", card.ClientEventId, 30000));
        var after = await As(kit, token, Svc<ReadToday>(kit), default(None));
        Assert.Equal(0, after.Value.New);
        Assert.Equal(1, after.Value.DoneToday);
        Assert.Contains(DateOnly.FromDateTime(DateTime.UtcNow), after.Value.Days);
        // the wrong card is due again in ten minutes, so nothing is open now
        Assert.True((await As(kit, token, Svc<NextCard>(kit), default(None))).Value.Done);
    }

    [Fact]
    public async Task Settings_out_of_range_are_rejected_with_every_wrong_field()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("Learner Settings", "admin");

        var defaults = await As(kit, token, Svc<ReadLearnerSettings>(kit), default(None));
        Assert.Equal(new LearnerSettings(10, 10, true, 1.0), defaults.Value);

        var bad = await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(31, 0, true, 2.0));
        Assert.Equal(ErrorKind.Invalid, bad.Error!.Kind);
        Assert.Equal(["goal_minutes", "new_per_day", "voice_rate"], bad.Error.Fields!.Keys.Order().ToArray());
        Assert.Equal(new LearnerSettings(), (await As(kit, token, Svc<ReadLearnerSettings>(kit), default(None))).Value);   // nothing was saved

        var one = await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(30, 60, false, 0.5));
        Assert.True(one.Ok);
        var again = await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(5, 15, true, 1.5));
        Assert.True(again.Ok);
        Assert.Equal(new LearnerSettings(5, 15, true, 1.5), (await As(kit, token, Svc<ReadLearnerSettings>(kit), default(None))).Value);
    }

    [Fact]
    public void The_day_starts_at_midnight_of_the_zone_of_the_person()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        // 00:30 in Berlin on 13 Dec is 23:30 UTC on 12 Dec: it belongs to the 13th, whose day began at 23:00 UTC
        var review = new DateTimeOffset(2026, 12, 12, 23, 30, 0, TimeSpan.Zero);
        var start = LearnDay.Start(review, berlin);
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 23, 0, 0, TimeSpan.Zero), start);
        Assert.True(review >= start);
        // summer time: the 35-day list starts 34 days back at local midnight
        Assert.Equal(new DateTimeOffset(2026, 6, 29, 22, 0, 0, TimeSpan.Zero), LearnDay.Start(new DateTimeOffset(2026, 7, 5, 10, 0, 0, TimeSpan.Zero), berlin, 5));
        Assert.Equal(new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero), LearnDay.Start(new DateTimeOffset(2026, 12, 13, 8, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc));
    }

    [Fact]
    public async Task Today_counts_the_day_of_the_zone_of_the_person()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Zone", "admin");
        // one of these two zones is on another calendar day than UTC at any moment
        var now = DateTimeOffset.UtcNow;
        var zone = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Kiritimati")).Date != now.UtcDateTime.Date ? "Pacific/Kiritimati" : "Pacific/Pago_Pago";
        await Exec(kit, "insert into user_settings (user_id, key, value) values ($1, 'zone', to_jsonb($2::text))", id, zone);
        var (word, answer) = await AWord(kit);
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good))).Ok);

        var today = await As(kit, token, Svc<ReadToday>(kit), default(None));
        Assert.Equal(1, today.Value.DoneToday);
        var local = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zone)).Date);
        Assert.Equal([local], today.Value.Days);
        Assert.NotEqual(DateOnly.FromDateTime(DateTime.UtcNow), local);
    }

    /// <summary>A published (or other) word of the test, easier than every starter word, with one answer.</summary>
    private static async Task<Guid> AddWord(AppKit kit, string external, string indonesian, string german, string status = "published")
    {
        var id = Guid.CreateVersion7();
        await Exec(kit, "insert into words (id, external_id, indonesian, german, part_of_speech, difficulty, source, status) values ($1, $2, $3, $4, 'noun', 1, 'kata-starter', $5)", id, external, indonesian, german, status);
        await Exec(kit, "insert into word_answers (word, text, normalized, is_primary) values ($1, $2, $2, true)", id, indonesian);
        return id;
    }

    [Fact]
    public async Task A_word_that_cannot_be_asked_never_takes_a_new_word_slot()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("Learner Unsafe", "admin");
        var hotel = await AddWord(kit, "a-test-hotel", "hotel", "Hotel");     // the same in both languages: the answer stands in the prompt
        Assert.True((await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(NewPerDay: 1))).Ok);

        var today = await As(kit, token, Svc<ReadToday>(kit), default(None));
        Assert.Equal(1, today.Value.New);                                   // counts the usable word, not hotel
        var next = await As(kit, token, Svc<NextCard>(kit), default(None));
        Assert.False(next.Value.Done);
        Assert.NotEqual(hotel, next.Value.Card!.WordId);
    }

    [Fact]
    public async Task A_retired_word_does_not_block_the_session_or_the_count()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Retired", "admin");
        var (word, answer) = await AWord(kit);
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good))).Ok);
        await Exec(kit, "update cards set due_at = now() - interval '1 day' where user_id = $1", id);
        Assert.Equal(1, (await As(kit, token, Svc<ReadToday>(kit), default(None))).Value.Due);

        await Exec(kit, "update words set status = 'retired' where id = $1", word);
        Assert.Equal(0, (await As(kit, token, Svc<ReadToday>(kit), default(None))).Value.Due);
        var next = await As(kit, token, Svc<NextCard>(kit), default(None));
        Assert.False(next.Value.Done);
        Assert.NotEqual(word, next.Value.Card!.WordId);
    }

    [Fact]
    public async Task An_answer_id_used_for_another_word_is_a_conflict_and_writes_nothing()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Reuse", "admin");
        var (word, answer) = await AWord(kit);
        var other = await AddWord(kit, "a-test-other", "lainnya", "anderes");
        var e = Guid.CreateVersion7();
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Good))).Ok);

        var reused = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(other, e, "lainnya", Rating.Good));
        Assert.Equal(ErrorKind.Conflict, reused.Error!.Kind);
        Assert.Equal(ReviewWrite.EventOfOtherWord, reused.Error.Code);
        var wrong = await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(other, "zzzzzz", e));
        Assert.Equal(ReviewWrite.EventOfOtherWord, wrong.Error!.Code);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));
        Assert.Equal(1, await Count(kit, "select count(*) from cards where user_id = $1", id));
    }

    [Fact]
    public async Task Two_answers_with_one_id_at_once_write_one_review()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Race", "admin");
        var (word, answer) = await AWord(kit);
        var e = Guid.CreateVersion7();
        var both = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, e, answer, Rating.Good))));
        Assert.All(both, r => Assert.True(r.Ok));
        Assert.Single(both, r => !r.Value.Repeated);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));
    }

    [Fact]
    public async Task The_same_card_shows_the_same_choices_when_it_is_loaded_again()
    {
        await using var kit = await AppKit.StartAsync();
        var (_, token) = await kit.AddPersonAsync("Learner Reload", "admin");
        var first = (await As(kit, token, Svc<NextCard>(kit), default(None))).Value.Card!;
        for (var i = 0; i < 5; i++)
        {
            var again = (await As(kit, token, Svc<NextCard>(kit), default(None))).Value.Card!;
            Assert.Equal(first.WordId, again.WordId);
            Assert.Equal(first.Options, again.Options);      // same four, same order: a reload does not show which one stays
            Assert.NotEqual(first.ClientEventId, again.ClientEventId);
        }
    }

    [Fact]
    public async Task A_card_that_is_not_due_and_a_new_word_over_the_limit_are_refused()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Gate", "admin");
        Assert.True((await As(kit, token, Svc<SaveLearnerSettings>(kit), new LearnerSettingsChange(NewPerDay: 1))).Ok);
        var (word, answer) = await AWord(kit);
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good))).Ok);

        // the card is due in days now
        var early = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good));
        Assert.Equal(ErrorKind.Conflict, early.Error!.Kind);
        Assert.Equal(ReviewWrite.NotDue, early.Error.Code);
        var earlyWrong = await As(kit, token, Svc<CheckAnswer>(kit), new CheckAnswerInput(word, "zzzzzz", Guid.CreateVersion7()));
        Assert.Equal(ReviewWrite.NotDue, earlyWrong.Error!.Code);

        // the limit of one new word a day is used: a second new word is refused, however it is asked
        var second = await AddWord(kit, "a-test-second", "kedua", "zweites");
        var over = await As(kit, token, Svc<RateCard>(kit), new RateCardInput(second, Guid.CreateVersion7(), "kedua", Rating.Good));
        Assert.Equal(ReviewWrite.NotDue, over.Error!.Code);
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));
        Assert.Equal(1, await Count(kit, "select count(*) from cards where user_id = $1", id));

        // when it is due, it is accepted
        await Exec(kit, "update cards set due_at = now() - interval '1 minute' where user_id = $1", id);
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good))).Ok);
    }

    [Fact]
    public async Task A_word_with_cards_cannot_be_deleted_but_a_person_takes_their_cards_along()
    {
        await using var kit = await AppKit.StartAsync();
        var (id, token) = await kit.AddPersonAsync("Learner Delete", "admin");
        var (word, answer) = await AWord(kit);
        Assert.True((await As(kit, token, Svc<RateCard>(kit), new RateCardInput(word, Guid.CreateVersion7(), answer, Rating.Good))).Ok);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => Exec(kit, "delete from words where id = $1", word));
        Assert.Contains(ex.SqlState, new[] { PostgresErrorCodes.RestrictViolation, PostgresErrorCodes.ForeignKeyViolation });
        Assert.Equal(1, await Count(kit, "select count(*) from reviews where user_id = $1", id));
        // the person's rows still go with the person (AUTH-12)
        await Exec(kit, "delete from users where id = $1", id);
        Assert.Equal(0, await Count(kit, "select count(*) from cards where user_id = $1", id));
    }
}
