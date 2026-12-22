-- The id of a mark, so it can be taken back by it (unmark_lesson, the undo of mark_lesson_done).
alter table lesson_done add column id uuid not null default gen_random_uuid() unique;
