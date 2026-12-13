# State (hand-over, 2026-12-13 22:15)

**Now:** `build/words-ready` builds and passes on GitHub CI (run 49164055422: dotnet build, dotnet test tests/Kata.Tests with database and page budgets, docker image; all green, 22:10). It is `build/words` + `build/fix-words` (words review items 1-12, all compiled; none taken out) + the known faults and three merge compile fixes (`using Base.Data`, `using Base.Accounts`, a lambda for `Normalize`). Not run: `base/tools/check.sh` (file rules, walkthrough at 375/1440), because the local queue was full; PR #2 into `dev` is open.

**Next:** fix what CI reports on this branch; look at `/`, `/learn`, `/words`, `/lessons/*` at 375 and 1440 px; merge PR #2 into `dev`; delete the merged build branches; sync base (newest tag) and switch to base's parts (`docs/PLAN-SLICES.md`).

## Before (2026-12-13 17:15)

**Stopped at 17:10 on the coordinator's order (token limit); restart after midnight.** Nothing of today has been compiled or tested, because devq tier 3 never got a slot.

- `build/words` (pushed) holds: slices 1-3, part 4a (learning data and services), the learning review fixes (`build/fix-learn`), part 5 lessons (with gate fixes) and part 4b Heute/Lernen (with gate fixes). Reviews and the verified fix list are in `docs/reviews/2026-12-13-*`.
- `build/fix-words` (pushed): words review items 1-4 committed; items 5-12 are a work-in-progress commit, not compiled. It also adds `learn.write` to the member role, which the merged code needs. Next: finish items 5-12, merge into build/words.
- Then ONE bundled `devq nice -n 10 dotnet build -v q`, fix compile errors, ONE `check.sh --quick`, then the full check with walkthrough, look at /, /learn, /words and /lessons/* at 375 and 1440 light/dark, then merge into dev.
- Waiting for base: SpeakButton with a rate and TextFold.Fold (dev.4), DaySquares and DayLabel.WriteDate; Indonesian UI (dev.3), sync with base's `scripts/sync-base.sh`, plan in `docs/PLAN-SLICES.md` "Switch to base's parts".
- Open in the user concept: lesson tiles on Heute, progress numbers, "Diese Runde", the card's topic and part of speech, the date under the greeting.
- No release while any stopgap is in the app (owner). v0.1.0 = online learning; the repo becomes public then, after a privacy check of the whole history.

## Earlier notes


Branch `build/words` (slices 1 to 3 of `PLAN.md`), merged with `build/learning`. Base copy is 2.0.0-dev.68; v2.0.0 is released and is synced after this lands in `dev`.

- **Slices 1 and 2:** the four places (Heute, Lernen, Fortschritt are empty states for now); migrations 003 (sources, topics, words, word_answers, word_forms) and 004 (drops the start app's items); the starter import at start (SHA-256 checked, idempotent); the word list `/words` with search, topic chips, speaker, side panel and `/words/sources`.
- **Slice 3:** `src/Kata/Logic/Learning/` (`Fsrs`, `AnswerCheck`, `TextFold`, `ExerciseSafety`, `SessionOrder`), pure and tested, a stopgap for base (C-14). `TextFold` is a small NFKC stand-in, because the app runs with invariant globalization.
- **Slice 4a (branch build/learn-data):** migration 005 (cards, reviews, learner_settings) and the learning services in `src/Kata/Service/Learning/` (NextCard, CheckAnswer, RateCard, ReadToday, Read/SaveLearnerSettings), tested without a page; a day is a UTC day for now.
- **Slice 4b (branch build/learn-pages):** Heute (`Pages/Home/TodayPage.cs`), Lernen (`Pages/Learn/`, permission `learn.write`, post check then post rate then redirect, keys in `LearnPage.js`) and the learner card in the settings. Not yet looked at in a browser. Open: the lesson tiles on Heute, the progress numbers (words learnt, problem words), the side card "Diese Runde", and the card's topic and part of speech.
- **Next:** `docs/PLAN-SLICES.md` (4a data and services, 5 lessons, 4b pages, 6 offline).
- **Base wishes** (sent to the base chief on 2026-12-13): Indonesian as a third language, offline data and speech are on base's list for 2.1; base has no timed trigger, so Kata builds the daily reminder worker itself (milestone 2).
- **Not checked yet:** the full check of this branch is waiting in devq (tier 3), and the pages have not been looked at.
- **Slice 5 (branch `build/lessons`):** three lessons (`aussprache`, `zahlen`, `begruessung`) at `/lessons/{slug}`, one step per post, done state in `lesson_done` (migration 006) via `MarkLessonDone`; `ReadLessons` is ready for the tiles on Heute. Not looked at yet; the look needs the owner's yes. The hear step needs script for the speaker.
- The date line under the greeting on Heute: waits for base's date part (DayLabel only writes "today" for today; asked base for a plain date writer).

## Known before the first build (learning fix builder, 17:50)

- `src/Kata/Logic/Words/StarterImport.cs` uses `AnswerCheck` without `using Kata.Logic.Learning;` (one-line compile fix).
- `StarterImportTests.The_import_is_idempotent_570_words_and_no_duplicates` expects 0 and gets 2: the test compares with `lower(btrim(indonesian))`, while the stored form now drops the hyphen (sama-sama, anak laki-laki). Fix the test to use `AnswerCheck.Normalize`.
- Everything else of the learning fixes was green in the builder's quick check (scratch copy with that one using line).
