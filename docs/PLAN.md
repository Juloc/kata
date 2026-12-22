# Kata: the plan

Status: **plan only, nothing built.** Written 2026-12-11 from the confirmed [SCOPE.md](SCOPE.md) (2026-11-30), the stock-taking in [INVENTORY.md](INVENTORY.md) and a fresh read-only look at the archived old app. SCOPE.md still wins where the two disagree. Building starts only after the owner's yes.

## What the app is for

The family learns Indonesian from German, a few minutes a day, mostly on the phone, also without a network. Kata brings each word back just before it would be forgotten (spaced repetition, FSRS), teaches the first steps in short guided lessons, and speaks every word with the browser's voice. It is a JulOS app: it opens in a JulOS window, comes from the JulOS store with one click, and uses the shared PostgreSQL.

## What the old app gives us (read 2026-12-11)

The old Kata (archived private repository, version 0.4.0, last push 2026-09-13) was a complete PWA on EF Core, Identity and Razor Pages. It is not running any more: the docker app lists no Kata stack and the shared database server has no Kata database. Its 0.4.0 migration had already reset all learning progress on purpose. **So there is no progress to move; everyone starts fresh.**

| What | Found | Fate |
|---|---|---|
| 570 starter words, 25 topics (20 or more words each: greeting, family, numbers, food, travel, body, weather …), 199/200/171 at difficulty 1/2/3, 20 entries with word forms | `data/starter/` (manifest with sha256, gzip JSON in 4 parts), each entry with a stable `externalId` (`core-0001` …) | **take all**: imported once from the manifest, sha256 checked, `externalId` kept as the key so a later import updates instead of doubling |
| 570 example sentences | **all 569 are made from four templates** ("Saya melihat X itu." 360 times, "Kata X sering digunakan." 100 times …), the German often wrong ("Ich sehe dort: Land.") | **not taken as content**. Gap sentences and listening need real sentences: see decision 1 |
| Alternatives, pronunciation hints, explanations | none in the data | added later in the content admin (milestone 4) |
| FSRS scheduler `kata-fsrs-1.0` (74 lines), golden-master tests | `SchedulingEngine.cs`, `docs/LEARNING-MODEL.md` | take the logic and the golden values |
| "Answer never visible beforehand" validator (144 lines) | `ExerciseSafetyValidator.cs` | take the rules |
| Answer check: NFKC, trim, lower case, spaces; typo hint by Levenshtein, never accepted | `docs/LEARNING-MODEL.md` | take |
| Session order: overdue, due today, problem words, new up to the limit (10) | `docs/LEARNING-MODEL.md` | take |
| Problem words: score from recent errors, difficulty, stability; leech from 6 lapses | `ProblemSessionService.cs` | take the rules (milestone 3) |
| Offline: session in IndexedDB, queue keyed by `clientEventId`, `/api/sync/batch` ≤ 100, unique `(user, clientEventId)` | `docs/OFFLINE-SYNC.md` | take the pattern; it becomes a base part |
| Gap span `(start, length)` in the target sentence, never a text search | `docs/CONTENT-MODEL.md` | take |
| Content quality states Draft → Published | `docs/CONTENT-MODEL.md` | take, smaller: `draft`, `checked`, `published`, `rejected` |
| Separate lexeme/sense/translation tables, two course directions, German articles and plurals as grammar cards | `Normalized*` (≈ 100 KB of code) | **not taken**: one direction only (SCOPE rule 1); a word row with its answers is enough |
| EF Core, Identity, Google login, setup wizard, own admin of users | `Kata.Infrastructure`, `Kata.Web` | not taken: base brings accounts, invitations, roles, settings |

## Main screens

The pictures are `docs/mockup-*.png` (phone 375 px and wide 1440 px, light).

1. **Heute (start).** One big button "Lernen" with today's count (due + new), the daily goal as a ring, the last weeks as squares (a streak without penalties: a missed day is just an empty square), the guided lessons as tiles with a tick when done. Online/offline state is the base's quiet line.
2. **Lernen (the session).** One card at a time, a thin progress bar on top. The German word (with part of speech and topic); the Indonesian answer is typed or chosen from four. After answering: right or wrong in clear words, the correct Indonesian word with a speaker button, the example sentence when one is published, then the rating (decision 2: a wrong answer is rated by itself, a right one offers Hard / Good / Easy). Keyboard on wide: Enter to check, 1–3 to rate. Works offline after one online visit.
3. **Wörter (word list).** Search, topic chips, each word with Indonesian, German, a strength mark (new, learning, strong, problem) and a speaker. Wide: a table with sort and the base's side panel for the word's detail (forms, example, history of answers).
4. **Fortschritt (progress).** Words learnt, retention estimate (named an estimate, never a measurement), minutes per day as a chart, problem words with their reasons. On the phone it is its own place; on wide it shares the start page.
5. **Lektionen.** Three in milestone 1: pronunciation (the letters that differ from German: c, j, ng, ny, sy, kh, e), numbers 1–10, greetings. A lesson is a short fixed sequence of see, hear, choose, type; content is a file in the repository, not a table.
6. **Settings** (base's settings page plus one card): new words per day (default 10), daily goal in minutes, voice on/off and speed, delete offline data on this device.
7. **Admin (milestone 4):** words, alternatives, sentences with the marked gap, sources and licences, import with a dry run.

The navigation is the base's shell: places Heute, Lernen, Wörter, Fortschritt; Lektionen are reached from Heute.

## Data (plain SQL, own migrations, schema `kata` in the shared PostgreSQL)

Content (shared by the family):

- `sources` (key, name, licence, url, attribution): `kata-starter`, CC BY 4.0.
- `topics` (slug, name per language de/en/id).
- `words` (id, external_id unique, indonesian, german, part_of_speech, topic, difficulty 1–3, register, note, source, status).
- `word_answers` (word, text, normalized, is_primary): the Indonesian answers that count; the primary one is shown.
- `word_forms` (word, form, kind): the 20 entries that have them.
- `sentences` (id, word, indonesian, german, gap_start, gap_length, status, source, made_by `person|ai`): only `published` sentences are ever shown.

Per person:

- `cards` (person, word, skill, difficulty, stability, due_at, reps, lapses, state, last_review_at; unique person+word+skill). Skill is `write` in milestone 1 (German → type or choose Indonesian); `listen` and `gap` come in milestone 2 with their own memory state.
- `reviews` (id, person, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler `kata-fsrs-1.0`; unique person+client_event_id): written once, never changed. Statistics read only from here.
- `lesson_done` (person, lesson slug, done_at).
- `learner_settings` (person, new_per_day, goal_minutes, voice, voice_rate).

Choosing or typing is decided by the card's state, not by the person: new and weak cards are chosen from four, stronger cards are typed. *Why:* recognising first and recalling later is easier for children and beginners, and one memory state per word keeps milestone 1 small.

## Base parts Kata uses

Accounts, invitations and roles (who may use it is never hard-wired; family first) · the shell with places, settings and `/account` · `Page`, `Service` with permissions, `RequestScope` · the kit: `Card`, `Button`, `Chips`, `ChoiceTiles` (the four answers), `Ring` (daily goal), `MonthSquares` (the streak), `Meter` (word strength), `Chart` and `Spark` (minutes per day), `Table` with `TablePanel`/`SidePanel` (word list and detail), `Steps` (lessons), `EmptyState`, `Toast` · `Pwa` (manifest, icons, the shell worker, the page without a network) · `Widget` for the JulOS desk ("12 words due today") · `Notifier` and phone push for an optional daily reminder · `HubAi` / `AskAi` for every AI feature (AI-01) · installed by JulOS through the docker app (decision 370) with the shared PostgreSQL.

AI (all through `HubAi`, prompts in English, the person's daily limit; without a hub everything else works): `kata.explain` (why this answer was wrong, two sentences), `kata.sentences` (draft example sentences with the gap marked; they land as `draft` and are shown only after a person approves them; milestone 2, decision 1), `kata.explain` and voices in milestone 5.

## What base or JulOS lacks

| Missing | Who needs it | Plan (C-14) |
|---|---|---|
| **A third interface language, Indonesian.** Base hard-wires `de` and `en` (`Texts.Languages`, `BaseApp`, the language choice in settings). | Kata (SCOPE rule 3) | Tell the base chief now. Until it lands, Kata ships German and English and keeps its own `id` texts ready in its text files. |
| **Offline data**: a session kept in IndexedDB, a queue of answers with a client id, an idempotent batch door. Base's worker keeps only the static shell (SEC-08). | Kata now; finance and school-notes may want it | Built in Kata as a marked stopgap (`kata/offline.js`, `SyncDoor`), handed to base after it works. Security stays as in SEC-08: no page or answer of a session in the cache; IndexedDB is cleared on sign-out and on request. |
| **A learning module**: FSRS, answer check with typo hint, "answer never visible", problem words. | Kata now, piano later | Built in Kata as a stopgap (`Learning/` folder, pure logic, golden-master tests), handed to base when piano needs it (SCOPE rule 7). |
| **Speech**: a small helper that speaks a text with a given locale (`id-ID`, `de-DE`) and says plainly when the device has no such voice. | Kata, piano maybe | Now Kata uses base's `SpeakButton` (own stopgap removed). |
| **A daily timed reminder** (push at a time the person picks). | Kata; todo and calendar may already have one | Ask the base chief whether a timed notification exists; if not, a small worker in Kata. |
| **JulOS store entry** for Kata | JulOS | The store entry comes from the app's `install.json`; nothing to build in JulOS. |

## Slices of building (each ends on the owner's phone)

Milestone 1 of SCOPE.md, cut into slices a Sonnet builder can finish one at a time:

1. **The app exists.** `new-app.sh kata`, private repository, branch `dev`, accent and icon, places, German and English texts, `install.json`; opens in a JulOS window.
2. **The words are in.** Migrations; the 570 words and 25 topics imported from the old manifest (sha256 checked, `externalId` kept); the word list with search, topic chips and speaker; the sources page with the CC BY 4.0 attribution.
3. **The learning logic.** FSRS port with the old golden-master values, answer check, safety check, session order. Pure code and tests, no page.
4. **Learning online.** Today's session, choose and type, the rating, speech, the start page with ring and squares.
5. **Three lessons.** Pronunciation, numbers 1–10, greetings.
6. **Offline.** Session in the browser, queue, sync door; tested twice (answer offline, reload, go online, nothing counted twice). The desk widget.

Then milestones 2 to 5 of SCOPE.md, changed by the decisions below: milestone 2 also gets the AI sentence drafts with their approval page and the optional daily push; milestone 3 also gets the family overview.

## The owner's decisions (form, 2026-12-11)

1. **Sentences: AI drafts, a person approves.** The 570 words come over; the 570 template sentences do not. Example and gap sentences are drafted by the AI through the hub (`kata.sentences`, `HubAi`) with the gap marked, land as `draft`, and are shown to learners only after a person with the content role approves them. *Consequence:* gap sentences and listening (milestone 2) need sentences, so the sentence drafts and a small approval page move from milestone 5 into milestone 2; explanations of mistakes and AI voices stay in milestone 5. Without a hub, sentences can still be typed by hand on the same page.
2. **Rating: automatic plus three buttons.** A wrong answer is rated "Again" by itself. A right answer shows Hard / Good / Easy with "Good" chosen (Enter), as in the picture. FSRS keeps all four ratings inside; only the screen is simpler. *Why:* the screen stays simple, also for children (the reason given in the form).
3. **Family: an overview.** A card on the start page and on Fortschritt shows who in the family learned today and everyone's learning days (the squares). Mistakes, problem words and answers stay private to each person. *Data:* a service reads, per person of the app, only the days with reviews; nothing else of another person leaves the server. Built with the statistics in milestone 3.
4. **Reminder: widget and optional push.** A JulOS desk widget "12 words due today" in slice 6; each person may switch on a daily push at a time of their choice, off by default (milestone 2; uses the base's `Notifier` and phone push, the timed trigger as noted in "What base or JulOS lacks").

Next: nothing is built until the owner says "start". Then slice 1 (`new-app.sh kata`) and the messages to the base chief (third language, offline part, timed reminder).
