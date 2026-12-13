# State (hand-over)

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
