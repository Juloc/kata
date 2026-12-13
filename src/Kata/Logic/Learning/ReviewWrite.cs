using Base.Data;
using Kata.Learning;

namespace Kata.Logic.Learning;

/// <summary>
/// The write of one review (SVC-01: it takes the transaction, never opens one). Every statement names the owner (DATA-03). The same <c>client_event_id</c> of a person writes one review: a repeat
/// changes nothing and gets the first result back.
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

    public static async ValueTask<ReviewOutcome> Write(SqlTx tx, Guid user, Guid word, Guid eventId, Rating rating, string given, bool correct, int ms, DateTimeOffset now, CancellationToken ct)
    {
        var first = await tx.QueryAsync("""
            select r.rating, r.correct, c.due_at from reviews r join cards c on c.id = r.card
            where r.user_id = $1 and r.client_event_id = $2
            """, r => new ReviewOutcome((Rating)(r.GetInt16(0) - 1), r.GetBoolean(1), r.GetFieldValue<DateTimeOffset>(2), true), ct, user, eventId);
        if (first.Count == 1) return first[0];

        await tx.ExecAsync("""
            insert into cards (id, user_id, word, due_at) values ($1, $2, $3, $4)
            on conflict (user_id, word, skill) do nothing
            """, ct, Guid.CreateVersion7(), user, word, now);
        // the row is locked, so two answers of one card (two devices) are written one after the other
        var card = (await tx.QueryAsync("select id, word, difficulty, stability, due_at, reps, lapses, last_review_at from cards where user_id = $1 and word = $2 and skill = 'write' for update", Map, ct, user, word))[0];
        now = Micro(now);       // the database keeps microseconds: the answer of a repeat must equal the first answer
        var next = Fsrs.Review(StateOf(card, now), rating, now);
        next = next with { Due = Micro(next.Due) };
        await tx.ExecAsync("""
            update cards set difficulty = $3, stability = $4, due_at = $5, reps = $6, lapses = $7, state = $8, last_review_at = $9
            where id = $1 and user_id = $2
            """, ct, card.Id, user, next.Difficulty, next.Stability, next.Due, next.Reps, next.Lapses, next.Stability < 3 ? "learning" : "review", now);
        await tx.ExecAsync("""
            insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
            values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)
            """, ct, Guid.CreateVersion7(), user, card.Id, eventId, (short)((int)rating + 1), given, correct, ms, now, Fsrs.Version);
        return new ReviewOutcome(rating, correct, next.Due, false);
    }
}
