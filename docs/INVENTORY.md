# Stock-taking: the old Kata (Kata-alt, last commit 2026-08-09, read only)

| Part | Where in Kata-alt | Size | Fate |
|---|---|---|---|
| FSRS scheduler (`kata-fsrs-1.0`: difficulty, stability, retrievability; Again/Hard/Good/Easy; 90 % retention; deterministic, golden-master tests) | `src/Kata.Infrastructure/SchedulingEngine.cs`, `docs/LEARNING-MODEL.md` | 74 lines | take the logic; shared with piano (note-reading drills) |
| "The answer is never visible beforehand" | `src/Kata.Application/ExerciseSafetyValidator.cs` | 144 lines | take; shared with piano |
| Offline sync: IndexedDB session and queue, `/api/sync/batch` (≤ 100), unique `(user, clientEventId)`, idempotent | `docs/OFFLINE-SYNC.md` | 27 lines | pattern; candidate for base (finance, school-notes may want it) |
| 570 starter words (lemma, German, part of speech, topic, difficulty, examples), gzip+base64 in 4 parts, sha256 checked | `data/starter/` | 570 entries | take; licence: "Kata Starterredaktion" planned CC BY 4.0, **the owner must confirm** before a public repo |
| Answer checking: NFKC, trim, lower case, typo hint by Levenshtein but never accepted | `docs/LEARNING-MODEL.md` | – | take |
| Problem words (leech from 6 lapses), statistics from real reviews | `ProblemSessionService.cs`, `CourseStatisticsService.cs` | ~150 lines | take the rules |
| EF Core, Identity, Razor Pages, Google login | `src/Kata.Infrastructure`, `src/Kata.Web` | – | not taken: base has plain SQL, own accounts, plain JS |

Shared with piano: the scheduler, the "answer never visible" check, problem items and statistics. Proposal: one small learning module, first in Kata, handed to base when piano needs it (CODE-07).
Base needs a third language (Indonesian) for Kata's interface, or at least for its content.
