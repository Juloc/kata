-- Deleting a word must never delete what people learned of it: cards.word no longer cascades. A word that people have learned is retired (status), not deleted;
-- deleting the person (user_id) and the card's reviews (reviews.card) still cascade (AUTH-12).
alter table cards drop constraint cards_word_fkey;
alter table cards add constraint cards_word_fkey foreign key (word) references words (id) on delete restrict;
