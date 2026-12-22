# Kata: the exact plan of slices 4 to 6 (chief, 2026-12-13)

Read with `PLAN.md` (the what and why). This file is the how: files, shapes, tests, and what "done" means. One builder per part, one branch each. No two parts touch the same files. Each part is checked with `base/tools/check.sh` through `devq nice -n 10`.

The base is v2.0.0. The kit has `Ring`, `MonthSquares`, `ChoiceTiles`, `Meter`, `Steps`, `Chart`, `Spark`, `Widget`, and `Notifier` in Base.Web. Look at `/base/catalog` before writing a part. A part that is missing is never built in Kata (owner, 2026-12-13: no stopgaps). It goes to the base chief, and the builder stops and reports.

The learning logic is in `src/Kata/Logic/Learning/`, namespace `Kata.Learning` (slice 3, pure): `Fsrs.Review(CardState, Rating, now)`, `AnswerCheck.Check(given, accepted)`, `ExerciseSafety.Validate(ExerciseTask)` and `SessionOrder.Plan(cards, now, newLimit)`.

## Part 4a: learning data and services (backend, no page)

Branch `build/learn-data`. Files: `Migrations/005_learning.sql`, `Data/Learning/*`, `Logic/Learning/ReviewWrite.cs`, `Logic/Learning/Exercise.cs`, `Service/Learning/*`, `tests/Kata.Tests/LearningServiceTests.cs`.

- **Migration 005:** the tables `cards`, `reviews` and `learner_settings`, exactly as in PLAN.md "Data". The person column is the base's person id type and is named as DATA-03 asks. `cards` is unique on (person, word, skill), with `skill = 'write'` only. `reviews` is unique on (person, client_event_id) and is never updated. It also stores `scheduler` = `Fsrs.Version`.
- **Exercise.cs (pure):** `Exercise For(WordWithAnswers w, CardState s, IReadOnlyList<WordWithAnswers> pool, Random rnd)`. It chooses from four when `s.Reps < 2 || s.Stability < 3`, and types otherwise. Distractors come from the same topic first, then the same part of speech, and are never an accepted answer of the word. The result is checked with `ExerciseSafety.Validate`. If it is not safe, the word is typed instead.
- **Services** (permission `words.read`, the person's own rows only):
  - `ReadToday`: the counts due, new, done today and minutes today, plus the learning days of the last 35 days.
  - `NextCard`: the next card of today's session via `SessionOrder.Plan`, as an `Exercise` plus a fresh `ClientEventId` (Guid v7). When nothing is left, it returns "done".
  - `CheckAnswer(cardOrWordId, given, clientEventId, ms)`: runs `AnswerCheck`. A wrong answer writes the review with Again right away, and a repeated id changes nothing. A right answer writes nothing yet. It returns `{correct, typoHint, primaryAnswer, intervals for Hard/Good/Easy}`.
  - `RateCard(clientEventId, rating ∈ Hard|Good|Easy)`: writes the review and the new card state in one transaction (`ReviewWrite`). A repeated `clientEventId` returns the first result and writes nothing.
  - `ReadLearnerSettings` / `SaveLearnerSettings`: new words per day 1–30 (default 10), goal minutes 1–60 (default 10), voice on/off and rate 0.5–1.5. Checked with a `Validator`.
- **Tests:** idempotency (the same clientEventId twice writes one review), a person never reads or rates another person's card, a wrong answer is rated Again automatically, the choice/type switch, and distractors are never an accepted answer.
- **Done:** check green, and the tests above named in the report.

## Part 5: the three lessons (content and lesson pages)

Branch `build/lessons`. Files: `content/lessons/*.json`, `Logic/Lessons/*`, `Service/Lessons/*`, `Pages/Lessons/*`, `Migrations/006_lessons.sql`, texts with the prefix `lesson.`, `tests/Kata.Tests/LessonTests.cs`.

- Three lessons as JSON files in the repository, embedded like the starter words: `aussprache` (c, j, ng, ny, sy, kh, e, each with 2 example words from the starter words), `zahlen` (satu … sepuluh) and `begruessung` (halo, selamat pagi/siang/sore/malam, terima kasih, sama-sama, apa kabar, baik). Steps are `see` (text plus speaker), `hear` (speaker only, choose from four), `choose` and `type`.
- `006_lessons.sql`: `lesson_done (person, slug, done_at)`, unique on (person, slug).
- Pages `/lessons/{slug}`: one step per request. The state is in the form (step number), so it works without script. Speech uses base's `SpeakButton`. The last step writes `lesson_done`.
- Service `ReadLessons` gives slug, title, minutes and whether it is done, for the tiles on Heute.
- **Done:** check green. Every step of each lesson is walked once (add the pages to `scripts/walkthrough-pages.txt`). Screenshots at 375 and 1440, light and dark, go to the chief. The look still needs the owner's yes.

## Part 4b: the pages Heute and Lernen (after 4a and 5 are in dev)

Branch `build/learn-pages`. Files: `Pages/Home/TodayPage.cs` and `Pages/Learn/*`. It removes the two placeholders from `PlaceholderPages.cs`.

- **Heute**, as `docs/mockup/heute.html` / `mockup-heute-*.png`: the greeting and date; the big card "N words for today: x reviews, y new" with the Lernen button; the daily goal as a `Ring`; the learning days of the last 5 weeks; the lesson tiles from `ReadLessons`; the progress numbers (words learnt, problem words).
- **Lernen**, as `docs/mockup/lernen.html`: one card per request (POST check → result → POST rate). The four choices are buttons in a form, typing is one field. The result shows right or wrong, the primary answer with the speaker, and the typo hint. A right answer gets Hard/Good/Easy with "Good" as the default submit (Enter). On wide screens there is a side card "Diese Runde" with right, wrong, open and time. Keys work as progressive script only: 1/2/3 and Enter. Without script, plain forms.
- **Done:** check green, the walkthrough goes through a session of 3 cards, screenshots of both pages at 375 and 1440, light and dark.

## Part 6: offline and the desk widget (after 4b)

It is planned when 4b is merged. It needs the pages' real form flow first.

## Milestone 2 note: daily reminder

Base has no timed trigger yet (base chief, 2026-12-13). Under the owner's rule of 2026-12-13 (no stopgaps), Kata does not build its own. The reminder waits for base's part, and so do offline data (part 6), the speech part and Indonesian as a third interface language.

## Switch to base's parts (when base v2.0.1-dev.4 or later is tagged)

Base takes over speech and the text fold. Indonesian as a UI language is in v2.0.1-dev.3. One builder, branch `build/base-switch`, after `scripts/sync-base.sh` from the base repository:

1. `Components/Speak/` (three files) is removed. Every `SpeakButton` use (`Pages/Words/*`, `Pages/Lessons/*`, `Pages/Learn/*`) moves to base's part. Speech must still work, and the hint when no voice exists must stay.
2. `Logic/Learning/TextFold.cs` is removed, and `AnswerCheck.Normalize` calls base's `TextFold.Fold`. The `AnswerCheckTests` for NFKC (full-width, ligature, combining accent) stay and must be green.
3. `BaseAppOptions.Languages = ["de", "en", "id"]` and `Texts/id.txt` with every key of de.txt. Topic names get an `name_id` column in a new migration, and the import fills it. The Indonesian texts must be written correctly. A key a native speaker should check is listed in the report.
4. The stopgap comments in `Logic/Learning/*` go away (base agreed on 2026-12-13 that the learning module is Kata's own), with one line in DECISIONS.md.
Done: the quick check is green, nothing in `src/` says stopgap, and the chief has looked at the pages.

## Search (base `docs/PLAN-SEARCH.md`, when base's declaration B1 exists)

Kata declares one live kind, `kata.word`. Its fields: `indonesian` (text), `german` (text), `topic` (enum, filter), `difficulty` (number, filter, sort). The href is `/words?panel=<id>` and the permission is `words.read`. Only published words are shown. A person's own learning data (cards, reviews) is never searchable.
