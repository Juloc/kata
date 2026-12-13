# State (hand-over, 2026-12-13 18:20)

`dev` still holds only the start (plan, scope, mockups, the app from base 2.0.0-dev.68). All work of 12 and 13 December is on build branches, **not compiled and not tested** (the queue of the old PC never gave Kata a slot). Nothing is released; no deploy is running.

## Branches

- `build/words`: the bundle that goes to `dev` next, holding slices 1-3 (word list, starter import, learning logic), part 4a (learning data and services), the verified review fixes of the learning logic and services, part 5 (three lessons), and part 4b (pages Heute and Lernen, learner settings), each with its gate fixes. `docs/STATE.md` there has the details, `docs/PLAN-SLICES.md` the plan, and `docs/reviews/2026-12-13-*` the reviews and the fix list.
- `build/fix-words`: the words review fixes. Items 1-4 are committed. Items 5-12 are a **WIP** commit, not compiled. It also gives the member role `learn.write`, which build/words needs.
- `build/fix-learn`, `build/lessons`, `build/learn-pages`, `build/learn-data`: already merged into build/words. They can be deleted after build/words is in dev.

## Next step

1. Finish the words fixes 5-12 on `build/fix-words` and merge it into `build/words`.
2. One `dotnet build` and fix the compile errors, then `base/tools/check.sh --quick`, then the full check.
3. Look at `/`, `/learn`, `/words` and `/lessons/*` at 375 and 1440 px, light and dark, then merge into `dev`.
4. Sync base (the newest tag) and switch to base's parts (plan in PLAN-SLICES.md "Switch to base's parts").

## Waiting for base

SpeakButton with a rate and TextFold.Fold (2.0.1-dev.4), DaySquares and DayLabel.WriteDate, Indonesian UI (2.0.1-dev.3). Offline data and the timed reminder come later from base. Kata builds none of them itself (owner: no stopgaps).

## Owner's decisions (13 Dec)

v0.1.0 comes when online learning works, and no release while any stopgap is in the app. The repository becomes public at the first release, after a privacy check of the whole history. Releases are bundled by the coordinator.

## Only on the old PC

Nothing (no local data, keys or files outside the repository).
