# Decisions

One sentence each, with the reason.

- Learning logic (`src/Kata/Logic/Learning/`) is pure code over records with the clock passed in, no pages and no database, because it can then be tested exactly and moved to base unchanged; the scheduler is a port of `kata-fsrs-1.0` of the old app with its golden-master values, so progress numbers stay comparable.
- The typo hint of the answer check allows distance 1 for words up to 7 letters and 2 for longer ones, and is only shown, never accepted, because a near miss is still a wrong answer.
