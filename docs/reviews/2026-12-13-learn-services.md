# Review 2026-12-13: learning data and services (Fable reviewer)

1. high: a problem word never leaves the session. NextCard.cs:26 loads every card with lapses >= 6 whether due or not; SessionOrder.cs:30 adds it; NextCard never says Done; ReadToday.Due does not count it. Fix: only problem cards not reviewed today.
2. medium: the same client_event_id sent twice at once gives an unhandled unique violation. ReviewWrite.cs:26-30 looks up before the card lock (line 37). Fix: repeat the lookup after `for update`, or insert with on conflict do nothing.
3. medium: the day is a UTC day although base knows the person's zone (Zones.For(caller), base/src/Base.Service/Zones.cs:47). NextCard.cs:22, ReadToday.cs:16, :23.
4. medium: retired words block the session. NextCard.cs:38-39 skips them, but they stay due at the front; with 10 (Tries) NextCard says Done forever; ReadToday.cs:19 counts them. Fix: join words with status = 'published'.
5. medium: trips over budget. NextCard.cs:28-40: a batch plus two trips per tried card (3 to 21). Fix: one batch for word and pool, filter unusable words in SQL.
6. medium: reloading reveals the right choice. NextCard.cs:34 Random.Shared, LearnSql.cs:18 random(); the option that stays across reloads is the answer. Fix: seed from (person, word, reps).
7. low: RateCard/CheckAnswer accept any published word, not only a due card; more new words than new_per_day possible. Own data only.
8. low: a repeat returns the card's current due_at, not the first result; an event id reused for another word returns that word's outcome (ReviewWrite.cs:27, no check c.word = $3). Fix: compare the word, Conflict on mismatch.
9. low: 005_learning.sql:7,:25 words -> cards -> reviews cascade; deleting a word deletes learning history. Fix: on delete restrict.
10. low: tests claim more than they test (LearningServiceTests.cs:160-168 one random draw; idempotency only sequential; no test for 1, 3, or another person's cards in NextCard).

## Verification (Fable verifier)
1 CONFIRMED. 2 CONFIRMED; better fix: insert the review first with `on conflict (user_id, client_event_id) do nothing`; when 0 rows, return the stored result; insert before the card update. 3 CONFIRMED (documented choice; base offers Zones.For(Caller), Call has Caller; pass the zone name into the SQL). 4 CONFIRMED (both queries). 5 CONFIRMED, latent (no page yet). 6 CONFIRMED; also the pool's `order by random()` must become deterministic (stable order, C# draws with a seed from person, word, reps). 7 CONFIRMED low. 8 CONFIRMED low; compare the word, Conflict on mismatch; soften comments (true first due would need a column). 9 PARTLY: only cards.word on delete restrict; keep cascade on reviews.card (AUTH-12 person delete). 10 CONFIRMED.
