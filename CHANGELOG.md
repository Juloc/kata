# Changelog

Versions follow SemVer. The version stands in `Directory.Build.props`.

## Unreleased

- The page Fortschritt shows your progress: words learnt, the estimated share you remember, minutes a day with the last 4 weeks as columns, your problem words and what you mixed them up with, your words by strength and what is due in the next 7 days.
- The four places Heute, Lernen, Wörter and Fortschritt; the 570 starter words with 25 topics, a searchable word list with topic chips, a speaker button and the sources page. The start app's example list is gone.
- Your AI can use Kata for you: it shows your day, searches words, quizzes you in a chat (the answers count as on the page), marks lessons and changes your learning settings. By default it asks before it changes anything. An answer can be taken back, so that the word is planned as before.
- Your AI can show your progress: words learnt, the estimated share you remember, minutes per day, how strong your words are, what is due in the next days and your problem words with the reasons.
- The speaker button is base's `SpeakButton`; Kata's own copy and its no-voice line are removed.
- Heute is new: one card with today's words and about how many minutes they take, which leads to learning, the daily goal beside it, and the three lessons as tiles. The learning days and the card with today's answers are gone.

## 0.1.0

- Made from base 2.0.0-dev.68 with `new-app.sh`.
