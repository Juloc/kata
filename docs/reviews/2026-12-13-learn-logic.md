# Review 2026-12-13: pure learning logic (Fable reviewer)

1. high: leech card served forever. SessionOrder.cs:30 (+ NextCard.cs:26,31): lapses >= 6 card in plan whether due or not. Fix: only if not reviewed today.
2. high: no upper bound on stability; Fsrs.cs:54,83-84 a review with zero elapsed still multiplies stability; ~20-30 ratings push AddDays past year 9999 -> ArgumentOutOfRangeException. Fix: clamp interval (36500 days) and stability.
3. medium: Fsrs.cs:61 every Again inside the 10-minute relearning loop counts a lapse; 7 wrong answers in one evening = permanent leech. Fix: count a lapse only when not already relearning, or let leech wear off. (May be faithful to the old app.)
4. medium-high: unsafe words (same in both languages, e.g. "radio") block new-word slots for ever. Exercise.cs:31-32 + SessionOrder.cs:32 + TodaySql.cs:13-16. Fix: filter words without a safe exercise before Plan, or limit after the filter.
5. medium: a distractor can be a correct answer. Exercise.cs:41-44 excludes only by Indonesian overlap, not equal German prompt (kami/kita = "wir"). Fix: exclude pool words with equal normalised German.
6. high: "today" is the UTC day (NextCard.cs:21-22).
7. medium: "due today" means due by now (SessionOrder.cs:28), not by end of day; start page count may disagree. Decide one cutoff.
8. high: dead overdue bucket SessionOrder.cs:26 (prefix of the due bucket); test cannot tell.
9. high: two normalisers disagree. AnswerCheck.cs:40-62 deletes punctuation ("anak-anak" -> "anakanak"), ExerciseSafety.cs:121-127 maps it to a space. Typed "anak anak" rejected for "anak-anak". Fix: one shared normaliser mapping dashes to a space.
10. medium: ExerciseSafety.cs:59-60 does not check ExpectedAnswer is among AcceptedAnswers.
11. high: dead parameters maxCards (SessionOrder.cs:13), ignorePunctuation (AnswerCheck.cs:15,40). Listening transcript checked only against the prompt (ExerciseSafety.cs:104).
Tests: FsrsTests pins only new cards (no constants of NextStability); SessionOrderTests miss 1 and 7; ExerciseTests miss POS tier and same-German distractors, wrong namespace; AnswerCheckTests miss hyphenated answers.

## Verification (Fable verifier)
1 CONFIRMED (Plan needs dayStart passed in). 2 CONFIRMED, reachable: new card 12x Easy / 18x Good with zero elapsed overflows; CheckAnswer.cs:30 previews dues so it throws one step earlier and the card can never be answered again. Clamp stability and interval (36500 d). 3 CONFIRMED. 4 CONFIRMED, severe: 11 starter words equal in both languages (April, Juni, Juli, September, Oktober, November, bank, hotel, sirup, bus, klinik); after "bus" (core-0244) no new word ever again at 10/day. Filter before Plan / in UnseenWords. 5 CONFIRMED: 5 German duplicate pairs (morgen pagi/besok, scharf pedas/tajam, warum mengapa/kenapa, obwohl meskipun/walaupun, damit agar/supaya). 6 PARTLY (documented choice). 7 PARTLY: same cutoff in ReadToday; only the comment and the leech/blocked counts differ. 8 CONFIRMED low. 9 CONFIRMED (sama-sama, anak laki-laki); better fix: keep the stored form and additionally compare with all spaces removed on both sides. 10 CONFIRMED low. 11 PARTLY low. Test gaps CONFIRMED.
