# State (hand-over)

Branch `build/words` (from `dev` f58b981): slices 1 and 2 of `PLAN.md`.

Done: the four places (Heute, Lernen, Fortschritt are empty states "comes in the next step"); migrations 003 (sources, topics, words, word_answers, word_forms) and 004 (drops the start app's items); the starter import at start (checked SHA-256, idempotent, no examples); the word list `/words` with search, topic chips, speaker, side panel and `/words/sources`; the start app's Items feature removed, settings kept.

Not yet: learning (FSRS), the strength mark in the list (a place is kept), offline, AI, the lessons. The base chief still has to hear about the speech stopgap (`Components/Speak/`) and the third interface language.

Check with `base/tools/check.sh`; the starter words are in `content/starter/` (CC BY 4.0, see its LICENSE.md).

## Paused (2026-12-12)

The owner paused the side apps to focus on JulOS, the main apps, To-Do and Calendar. This branch holds the builder's work as it stood when its session ended: **not built, not checked, not looked at** (no `check.sh` run, no screenshots). It is not merged into `dev`. To go on: run `base/tools/check.sh` through `devq nice -n 10`, fix what fails, look at `/words` at 375 px and 1440 px, light and dark, then merge into `dev`. Still open from the plan: tell the base chief about the third language, the offline part, the timed reminder and the speech stopgap (a note waits with the JulOS chief).
