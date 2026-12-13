using Base.Core;
using Base.Data;
using Kata.Learning;

namespace Kata.Logic.Learning;

/// <summary>
/// The write of one review (SVC-01: it takes the transaction, never opens one). Every statement names the owner (DATA-03). The same <c>client_event_id</c> of a person writes one review: a repeat
/// changes nothing and gets the stored rating and answer back (see <see cref="Write"/>).
/// </summary>
public static class ReviewWrite
{
    private static DateTimeOffset Micro(DateTimeOffset t) => new(t.Ticks - t.Ticks % 10, t.Offset);

    public static CardState StateOf(CardRow? card, DateTimeOffset now) =>
        card is null ? CardState.New(now) : new CardState(card.Stability, card.Difficulty, card.Due, card.Lapses, card.Reps, card.LastReview);

    /// <summary>The card of this person and word, or null when the person has not met the word yet.</summary>
    public static async ValueTask<CardRow?> LoadCard(SqlTx tx, Guid user, Guid word, CancellationToken ct) =>
        (await tx.QueryAsync("select id, word, difficulty, stability, due_at, reps, lapses, last_review_at from cards where user_id = $1 and word = $2 and skill = 'write'", Map, ct, user, word)).FirstOrDefault();

    public static CardRow Map(Npgsql.NpgsqlDataReader r) =>
        new(r.GetGuid(0), r.GetGuid(1), r.GetDouble(2), r.GetDouble(3), r.GetFieldValue<DateTimeOffset>(4), r.GetInt32(5), r.GetInt32(6), r.IsDBNull(7) ? null : r.GetFieldValue<DateTimeOffset>(7));

    /// <summary>The code of the error when a <c>client_event_id</c> that was written for one word comes again for another word.</summary>
    public const string EventOfOtherWord = "review.event_of_other_word";

    /// <summary>
    /// Writes the review. The review row goes in first, with <c>on conflict (user_id, client_event_id) do nothing</c>, so two answers with one id (a double click, two devices) write one review whatever the timing;
    /// the row of the card is locked first, so two answers of one card are written one after the other. A repeat (same person, same id, same word) writes nothing and returns the stored rating and answer
    /// with <see cref="ReviewOutcome.Repeated"/> true; its <c>Due</c> is the card's due time now (the first due time is not stored, so after later reviews it can be a later one). The same id for another word
    /// is a <see cref="ErrorKind.Conflict"/> with <see cref="EventOfOtherWord"/>, and nothing is written.
    /// </summary>
    public static async ValueTask<Result<ReviewOutcome>> Write(SqlTx tx, Guid user, WordWithAnswers wordRow, Guid eventId, Rating rating, string given, bool correct, int ms, DateTimeOffset now, DateTimeOffset dayStart, CancellationToken ct)
    {
        var word = wordRow.Id;
        // a repeat is found before anything is made (no card row for a word that only a wrong repeat names)
        if (await Stored(tx, user, word, eventId, ct) is { } known) return known;
        if (await NotAllowed(tx, user, wordRow, now, dayStart, ct) is { } refused) return refused;

        await tx.ExecAsync("""
            insert into cards (id, user_id, word, due_at) values ($1, $2, $3, $4)
            on conflict (user_id, word, skill) do nothing
            """, ct, Guid.CreateVersion7(), user, word, now);
        // the row is locked, so two answers of one card (two devices) are written one after the other
        var card = (await tx.QueryAsync("select id, word, difficulty, stability, due_at, reps, lapses, last_review_at from cards where user_id = $1 and word = $2 and skill = 'write' for update", Map, ct, user, word))[0];
        now = Micro(now);       // the database keeps microseconds: the answer of a repeat must equal the first answer
        var written = await tx.ExecAsync("""
            insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
            values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)
            on conflict (user_id, client_event_id) do nothing
            """, ct, Guid.CreateVersion7(), user, card.Id, eventId, (short)((int)rating + 1), given, correct, ms, now, Fsrs.Version);
        if (written == 0)       // another answer with this id was faster: it is the first, this is the repeat
            return await Stored(tx, user, word, eventId, ct) ?? throw new InvalidOperationException("The review that blocked this one is not there.");

        var next = Fsrs.Review(StateOf(card, now), rating, now);
        next = next with { Due = Micro(next.Due) };
        await tx.ExecAsync("""
            update cards set difficulty = $3, stability = $4, due_at = $5, reps = $6, lapses = $7, state = $8, last_review_at = $9
            where id = $1 and user_id = $2
            """, ct, card.Id, user, next.Difficulty, next.Stability, next.Due, next.Reps, next.Lapses, next.Stability < 3 ? "learning" : "review", now);
        return new ReviewOutcome(rating, correct, next.Due, false);
    }

    /// <summary>The code of the error when a word is neither due nor a new word within the day's limit.</summary>
    public const string NotDue = "review.not_due";

    /// <summary>
    /// A review is only for a card that is due now (or a problem word not seen today: <see cref="SessionOrder.LeechLapses"/>) or a word with no card yet that the day's limit of new words still allows and
    /// that can be asked at all. Else <see cref="NotDue"/>. Own data only, so a person can only do harm to their own memory, but the limit and the plan then mean something.
    /// </summary>
    private static async ValueTask<Error?> NotAllowed(SqlTx tx, Guid user, WordWithAnswers word, DateTimeOffset now, DateTimeOffset dayStart, CancellationToken ct)
    {
        var card = await LoadCard(tx, user, word.Id, ct);
        if (card is not null)
        {
            var problem = card.Lapses >= SessionOrder.LeechLapses && (card.LastReview is null || card.LastReview < dayStart);
            return card.Due <= now || problem ? null : Error.Conflict(NotDue, "This card is not due.");
        }
        if (!ExerciseMaker.IsUsable(word)) return Error.Conflict(NotDue, "This word cannot be asked.");
        var limit = (await tx.QueryAsync("select new_per_day from learner_settings where user_id = $1", r => r.GetInt32(0), ct, user)) is [var own] ? own : LearnerSettings.DefaultNewPerDay;
        var started = (await tx.QueryAsync(TodaySql.NewToday, r => r.GetInt32(0), ct, user, dayStart))[0];
        return started < limit ? null : Error.Conflict(NotDue, "The new words of today are done.");
    }

    /// <summary>The result of an id that was written already (a repeat), an error when it was written for another word, null when the id is new.</summary>
    private static async ValueTask<Result<ReviewOutcome>?> Stored(SqlTx tx, Guid user, Guid word, Guid eventId, CancellationToken ct)
    {
        var rows = await tx.QueryAsync("""
            select r.rating, r.correct, c.due_at, c.word from reviews r join cards c on c.id = r.card
            where r.user_id = $1 and r.client_event_id = $2
            """, r => (Outcome: new ReviewOutcome((Rating)(r.GetInt16(0) - 1), r.GetBoolean(1), r.GetFieldValue<DateTimeOffset>(2), true), Word: r.GetGuid(3)), ct, user, eventId);
        if (rows.Count == 0) return null;
        if (rows[0].Word == word) return rows[0].Outcome;
        return Error.Conflict(EventOfOtherWord, "This answer id was used for another word.");
    }
}
