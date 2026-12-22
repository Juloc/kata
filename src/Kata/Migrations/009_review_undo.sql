-- What the card held before a review, so undo_review puts it back exactly, whatever scheduler wrote the review (prev_reps 0: the review was the first of the word and made the card).
-- Reviews written before this script have none and cannot be taken back.
alter table reviews
  add column prev_difficulty     double precision,
  add column prev_stability      double precision,
  add column prev_due_at         timestamptz,
  add column prev_reps           int,
  add column prev_lapses         int,
  add column prev_state          text,
  add column prev_last_review_at timestamptz;
