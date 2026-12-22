# State (hand-over, 2026-12-22)

## Progress page (2026-12-22, branch `feat/progress-page`, on `feat/progress-data`)

`/progress` (`Pages/Progress/ProgressPage.cs`) is the owner's approved draft with base's `NumberStrip`, `Chart`, `Table` (explorer), and two `MainSide`, one inside the other; **not yet looked at in 2560 x 1440** (`walk-gh` has no such size). **Missing in base** (C-14): a page layout with a wide main column and two side columns (`MainSide` has one side of 320 px, so two are nested and at 1440 the words stand under the table, not above what is due as in the draft; `columns` halves made the table two-line at 1440), a goal line in a chart (the days that reached the goal are a series of their own), the value above a bar, a share bar that fills its width (the stacked bar stops short of its end, as every base chart leaves room above), a donut whose legend holds in a narrow column (`Chart.css` stacks it by the window, not by the panel), and groups of people for the family block, which would go at the end of the side column.

## Progress data (2026-12-22, branch `feat/progress-data`)

`ReadProgress` (tool `read_progress`, main) gives the progress page its numbers for the caller; the page is built on `feat/progress-page` (above). Rules in `Service/Learning/ReadProgress.cs`: learnt = card in state `review`; remembered = mean FSRS retrievability now; minutes = the last 28 days one by one and their mean; strength counts as `list_words`; due cards of the next 7 days (overdue count today); problem word = 3 or more wrong answers in 28 days (the draft plan says 6). No new index. Tests: `tests/Kata.Tests/ProgressTests.cs`, **not run locally** (queue); the GitHub run is their first.

- **Not built: the family's learning days** (`ReadFamilyDays`). base 2.0.1-dev.68 has no group of people: no group or household table, no claim that names one (`users` holds only roles), and no read of "the people of my group" with their names (`ListPeople` is admin only and everybody; `HubPeople` gives id and `sub`, no name). Needed from base: the membership and that read.

## Widget "Heute dran" (2026-12-22, branch `feat/widget-today`)

`/widgets/today` (`Pages/Home/TodayWidget.cs`), sizes 1x1 and 2x1, announced in `/api/about`; tests `tests/Kata.Tests/TodayWidgetTests.cs`. The tile is one link that opens in a new tab (the desk's frame may not navigate the desk). Built and tested by GitHub only.

- **Base lacks:** a description for a widget (`WidgetInfo` has a name only); a way for a widget to open a window of the desk without script.

## Word list (2026-12-22, branch `feat/words-fold`, on top of `feat/learn-card`)

`/words` uses base's details under the row (`TablePanel.Under`, decision 882); `WordDetails.cs` replaces the side panel. `?panel=<id>` opens a row that is on the shown page of the list; a word on another page opens nothing. No example sentence (the app holds none). Tests: `tests/Kata.Tests/WordsPageTests.cs`. Built and tested by GitHub only.

- Base: `SpeakButton` is written hidden and shown by its script, so no room is held for it; a phone row on `/words` still grows from 57 to 63 px while loading (walk of 2026-12-22: shift 0.049, limit 0.05). Base has no place for a state tag at the end of a phone row, so the mark stands after the German word.


## Learning card (2026-12-22, branch `feat/learn-card`)

Base 2.0.1-dev.69. The scheduler is base's `Fsrs` (`Base.Core`); Kata's copy is gone. The golden masters (`tests/Kata.Tests/Learning/FsrsTests.cs`) keep their numbers. `/learn` uses base's `LearnCard`, `RateButtons` and `IntervalText`; the page takes base's centred column by `Layout("learn stack")` (base has no page layout of its own for this). Tests: `tests/Kata.Tests/LearnPagesTests.cs`. Built and tested by GitHub only, not on the owner's machine.

## Heute, draft A (2026-12-22, branch `feat/today-card`)

The page `/` is base parts only (`TodayPage.css` is gone): the card "Heute dran" as one link (number, due, new, estimated minutes: median of the last 50 timed answers, 20 s without any), the daily goal with its ring beside it on a wide screen, the lessons as tiles below. The learning days are off the page (the owner's choice); `read_today` keeps them. The family block of the draft comes after the lessons (another branch).

- **Base lacks:** a large ring (`Ring` is 44 px, the draft's is 132 px with "4 von 10 min" inside); a link card with a large number (built from `ListRow` and `WidgetNumber`).

## Tool door (2026-12-22, branch `feat/ai-tools`, on top of `fix/kata-speak-base`)

Everything a person does is a tool: reads, `check_answer`, `rate_card`, `undo_review` (new), `mark_lesson_done`/`unmark_lesson`, `save_learner_settings`; `ReadWords`, `ReadSources`, `ReadLessons` are now `ListWords`, `ListSources`, `ListLessons` (a tool's name is its class name). Tests: `tests/Kata.Tests/ToolDoorTests.cs`.

- The two undo tools are not on the AI tools page (base), so a plain access token cannot call them; the hub can, and the person has Undo on "what my AI did".
- Reviews written before migration 009 cannot be taken back (`review.no_undo`).

## Before (2026-12-13 23:10)

**`dev` now holds slices 1-5:** word list with the 570 starter words, the learning logic (FSRS, answer check, safety check), learning data and services, the pages Heute and Lernen with the learner settings, and the three lessons; the words review fixes 1-12 are in. **GitHub CI is green** on it (build, tests with database and page budgets, Docker image; run 49166285373). The repository is public (owner's yes in the coordinator's form, 13 Dec).

**Not checked:** the pages were never looked at in a browser, and `base/tools/check.sh` (file rules, walkthrough at 375/1440, light/dark) has not run: the local queue gave tier 3 no slot tonight.

**Next step (in this order):**
1. `SHOTS_OUT=<scratch> SHOTS_PAGES="today=/ learn=/learn words=/words lesson=/lessons/aussprache settings=/settings" devq nice -n 10 dev/screenshots.sh`, look at every picture (phone and wide, light and dark), fix what is broken.
2. Delete the merged branches `build/words`, `build/words-ready`, `build/fix-words`, `build/fix-learn`, `build/lessons`, `build/learn-pages`, `build/learn-data`.
3. Sync base to its newest tag (`scripts/sync-base.sh`) and switch to base's parts (`docs/PLAN-SLICES.md` "Switch to base's parts"); since the owner's rule of 13 Dec (C-14) Kata builds a missing part directly in base instead of waiting.
4. Slice 6 (offline) per `docs/PLAN.md`.

**Open in the user concept** (from the 17:15 notes below): lesson tiles on Heute, the progress numbers, "Diese Runde", the card's topic and part of speech, the date under the greeting.

## Before (2026-12-13 17:15)

**Stopped at 17:10 on the coordinator's order (token limit); restart after midnight.** Nothing of today has been compiled or tested, because devq tier 3 never got a slot.

- `build/words` (pushed) holds: slices 1-3, part 4a (learning data and services), the learning review fixes (`build/fix-learn`), part 5 lessons (with gate fixes) and part 4b Heute/Lernen (with gate fixes). Reviews and the verified fix list are in `docs/reviews/2026-12-13-*`.
- `build/fix-words` (pushed): words review items 1-4 committed; items 5-12 are a work-in-progress commit, not compiled. It also adds `learn.write` to the member role, which the merged code needs. Next: finish items 5-12, merge into build/words.
- Then ONE bundled `devq nice -n 10 dotnet build -v q`, fix compile errors, ONE `check.sh --quick`, then the full check with walkthrough, look at /, /learn, /words and /lessons/* at 375 and 1440 light/dark, then merge into dev.
- Speech: now base's `SpeakButton` (stopgap `Components/Speak/` removed).
- Waiting for base: TextFold.Fold (dev.4), DaySquares and DayLabel.WriteDate; Indonesian UI (dev.3), sync with base's `scripts/sync-base.sh`, plan in `docs/PLAN-SLICES.md` "Switch to base's parts".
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
