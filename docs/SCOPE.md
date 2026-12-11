# Scope: what we build now

One page, to keep us on track. **This file says what we build, and it wins whenever a wish and this page disagree.** The owner's answers are in [SCOPE-QUESTIONS.md](SCOPE-QUESTIONS.md) (form, 2026-11-29); what exists in the old app is in [INVENTORY.md](INVENTORY.md).

Status: **confirmed by the owner on 2026-11-30.** Nothing is built yet. The plan puts Kata after todo and calendar.

## What the owner wants

The family learns Indonesian from German, a little every day, on the phone, also without a network. Words come back just before they would be forgotten. Pronunciation, numbers and first words come as short guided lessons.

## What this app is

`kata` is a language app for German speakers learning Indonesian. Spaced repetition (FSRS) brings each word back at the right time; short lessons teach the first steps; everything works offline and syncs later. It runs alone; AI through the hub only adds comfort.

## Rules (from the answers)

1. **One direction:** German → Indonesian. The other direction is a later idea, not 1.0.
2. **Who:** the family at first, with an account each and their own progress. Who may use the app is never hard-wired (base accounts, invitations, roles).
3. **Interface in German, English and Indonesian.** It needs the base's third language (base 0.6.0). German is the default.
4. **Offline from the start.** Sessions are kept in the browser, answers wait in a queue, and the sync is idempotent (one answer is never counted twice). The pattern is handed to the base (C-14).
5. **Audio:** the browser's own voices (de-DE, id-ID) now, AI voices through the hub later.
6. **Content:** the 570 starter words of the old Kata, published under CC BY 4.0 with attribution. The code is MIT.
7. **Shared with piano:** spaced repetition, "the answer is never visible beforehand" and problem items are built here first as stopgaps, then handed to base when piano needs them.
8. **Answers are checked strictly:** exact after normalising (NFKC, trim, case, spaces), or an explicitly kept alternative. A near miss gets a typo hint and is never accepted.

## Version 1.0

One milestone is open at a time. Each one ends in something the owner can open on the phone.

| # | Milestone | Done when |
|---|---|---|
| 1 | **First words, with repetition** | A person signs in and sees today's session: words due, then new ones (10 a day by default). The exercises are typing and choosing, with the answer never shown beforehand. Ratings are Again, Hard, Good and Easy, and FSRS plans the next day. There are three short guided lessons: pronunciation, numbers 1–10, and greetings. The 570 starter words are in. Words are spoken with the browser's voice. It works offline after one online visit, and the sync is checked twice. |
| 2 | **More ways to practise** | Gap sentences, listening, word families, the rest of the guided lessons (numbers, time, first sentences), a daily goal, and a streak without penalties. |
| 3 | **Problem words and statistics** | Problem words and leeches (from 6 lapses) with their reasons; statistics from real reviews only: words learnt, retention estimate, time per day. |
| 4 | **Content in the app** | An admin edits words, alternatives and examples. Import of CSV, JSON or TSV with a dry run first. Sources and licences are kept per entry and shown. |
| 5 | **AI through the hub** | Short explanations of a mistake, more example sentences, and AI voices, all through the hub with the person's daily limit (base `HubAi`). Without a hub the app works as before. |

### Done for 1.0 when all of this works, on the phone and wide, light and dark, online and offline.

## Out of scope for now

Indonesian → German as its own course, other languages, a community or sharing of decks, speech recognition, paid content.
