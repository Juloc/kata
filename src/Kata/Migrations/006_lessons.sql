-- The lessons a person has finished (the lessons themselves are files of the app, content/lessons/). One row per person and lesson; finishing again changes nothing.
create table lesson_done (
  -- a person's rows go with the person (AUTH-12)
  person   uuid not null references users (id) on delete cascade,
  slug     text not null,
  done_at  timestamptz not null default now(),
  unique (person, slug)
);
