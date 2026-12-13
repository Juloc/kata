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
- The starter import is skipped when the pack's SHA-256 equals the one stored in `import_state`, and removes alternatives the pack dropped, because a start must not run 1700 statements or undo later edits, while the pack stays the owner of its own answers.
- The word list sorts by Indonesian, German or topic with a keyset cursor of three parts (key value, Indonesian word, id), because one cursor per sort key keeps every page one bounded query; the topic chips count only the words that match the search.
