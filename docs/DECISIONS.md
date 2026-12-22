# Decisions

One sentence per small decision, with its reason.

- The starter data lives in `content/starter/` and is embedded in the app: `data/` is gitignored, and an embedded file needs no folder in the image.
- The SHA-256 of the manifest is the hash of the gzip bytes (the parts joined and base64-decoded), as the old app made it.
- The import runs at every start in one transaction and upserts by `external_id`, so a second start changes nothing and no word is made twice.
- The `examples` of the starter file are never read (the record has no place for them): the owner decided the template sentences are bad; sentences come later as AI drafts a person approves.
- The primary answer of a word is its lemma in the normal form (NFKC, trimmed, lower case, single spaces) so typed answers meet it in one form.
- The English topic names are Kata's own translation, kept in `StarterImport.EnglishTopicNames` by slug; the German names are the file's.
- The start app's `sk_items` table is dropped by migration 004 (earlier migrations never change, DATA-02); the Items pages, services, texts, tools, files and the AI question page went with it, settings stayed.
- The role `member` holds `words.read` and `learn.write` (a person learns); `viewer` holds only `words.read` (reads the word list, does not learn), so the two differ and the write services sit under `learn.write`.
- The word list is ordered by the Indonesian word and pages by cursor (50 a page); the topic chips and the search ask the server, so all 570 words are searched, not only the page on the screen.
- The speaker button is written hidden and shown by script only where `speechSynthesis` exists, so no row has a button that does nothing without script (PAGE-01); a press without an Indonesian voice shows a quiet hint instead of speaking with a wrong voice.
- Topic chips are written by a small component because the language of the person is known only when writing; the topic names go to the page in both languages.
One sentence each, with the reason.

- Learning logic (`src/Kata/Logic/Learning/`) is pure code over records with the clock passed in, no pages and no database, because it can then be tested exactly and moved to base unchanged; the scheduler is a port of `kata-fsrs-1.0` of the old app with its golden-master values, so progress numbers stay comparable.
- The typo hint of the answer check allows distance 1 for words up to 7 letters and 2 for longer ones, and is only shown, never accepted, because a near miss is still a wrong answer.
- The first release v0.1.0 comes as soon as online learning works (word list, lessons, Heute, Lernen); offline and the desk widget follow in v0.2, because the owner wants the app in use soon (owner, 2026-12-13).
- The repository becomes public at the first release, after a privacy check of the whole history (C-06), because the starter words are CC BY 4.0 anyway and the image is built on GitHub (owner, 2026-12-13).
- A card is identified by person and word (skill `write`), and a new word has no card row until its first review, because then "new" needs no extra writes and a card is never made for a word nobody answered.
- RateCard takes the answer again and checks it a second time, because the server must never rate a wrong answer better than Again whatever the page sends.
- The day of learning is the person's own day (`Zones.For(caller)`, midnight in their zone), because a UTC day ended in the middle of an evening for people in Europe and split their answers over two days.
- A problem word (6 lapses) that was reviewed today stays out of the plan until tomorrow, and a wrong answer inside the 10-minute relearning loop is not a new lapse, because else one bad evening made a word a problem word for ever.
- Stability and interval stop at 36500 days, because ratings at zero elapsed time multiplied them until the due date was out of range and the card could never be answered again.
- A word without a safe exercise (the same in both languages) never takes a new-word slot and a pool word with the same German is never a distractor, because the first blocked the session for ever and the second made a right answer wrong.
- An answer also counts when it equals an accepted one with all spaces removed on both sides, because "anak anak", "anak-anak" and "anakanak" are one answer for a learner.
- A review is inserted first with `on conflict (user_id, client_event_id) do nothing`; an id of another word is a Conflict (`review.event_of_other_word`), because two answers with one id must write one review and an id must not return the outcome of another word.
- RateCard and CheckAnswer refuse a card that is not due and a new word over the day's limit (`review.not_due`), and the write services need `learn.write`, because the plan and the limit mean nothing if any call can write.
- NextCard draws the choices with a seed from person, word and reps over a pool in stable order, because a reload that shows other choices tells which one is right.
- `cards.word` is `on delete restrict`, because deleting a word must never delete what people learned of it.
- The three lessons are JSON files in `content/lessons/` (embedded like the starter words) with the German meaning written in the file and checked against the starter words by a test, and the page keeps its state in the posted step number, because a page must work without script and the files can then be checked without a database.
- Lernen is one page with two posts (check, rate) and a redirect after the rating, and carries the shown card in hidden fields, because a reload must never rate twice and the services keep no session; the progress line is done today over done plus open.
- The starter import is skipped when the pack's SHA-256 equals the one stored in `import_state`, and removes alternatives the pack dropped, because a start must not run 1700 statements or undo later edits, while the pack stays the owner of its own answers.
- The word list sorts by Indonesian, German or topic with a keyset cursor of three parts (key value, Indonesian word, id), because one cursor per sort key keeps every page one bounded query; the topic chips count only the words that match the search.
- The repository became public on 2026-12-13, before the first release: the owner ticked Kata in the coordinator's form after a leak scan of the whole history (reported by the coordinator; a second scan here found nothing private either). This replaces the earlier decision to wait for the first release.
- As a tool `next_card` answers without the four choices (the page keeps them), because the right choice is the solution and a model must never read it from the answer; a model asks every card as one to type.
- Each review stores what the card held before it, and `undo_review` puts that back instead of replaying the reviews, because the stored state stays exact when the scheduler changes (base's `Fsrs` replaces this one).
