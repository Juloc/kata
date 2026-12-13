-- What a person learns: their cards, their reviews and their settings. Every row names its owner (DATA-03); deleting the person deletes their rows (AUTH-12).

-- one memory state per person and word; skill is 'write' (German to Indonesian) in milestone 1, 'listen' and 'gap' come later
create table cards (
  id             uuid primary key,
  user_id        uuid not null references users (id) on delete cascade,
  word           uuid not null references words (id) on delete cascade,
  skill          text not null default 'write' check (skill = 'write'),
  difficulty     double precision not null default 5,
  stability      double precision not null default 0,
  due_at         timestamptz not null,
  reps           int not null default 0 check (reps >= 0),
  lapses         int not null default 0 check (lapses >= 0),
  state          text not null default 'new' check (state in ('new', 'learning', 'review')),
  last_review_at timestamptz,
  unique (user_id, word, skill)
);
-- the session reads one person's cards that are due
create index cards_due_idx on cards (user_id, due_at);

-- one line per answer, written once and never changed; the statistics read only from here
create table reviews (
  id               uuid primary key,
  user_id          uuid not null references users (id) on delete cascade,
  card             uuid not null references cards (id) on delete cascade,
  -- the id the page or the phone made for this answer: sending it twice writes one review
  client_event_id  uuid not null,
  rating           smallint not null check (rating between 1 and 4),
  given_answer     text not null default '',
  correct          boolean not null,
  ms               int not null default 0 check (ms >= 0),
  reviewed_at      timestamptz not null,
  scheduler        text not null,
  unique (user_id, client_event_id)
);
create index reviews_user_day_idx on reviews (user_id, reviewed_at);

create function reviews_never_updated() returns trigger language plpgsql as $$
begin
  raise exception 'a review is never changed';
end $$;
create trigger reviews_no_update before update on reviews for each row execute function reviews_never_updated();

create table learner_settings (
  user_id       uuid primary key references users (id) on delete cascade,
  new_per_day   int not null default 10 check (new_per_day between 1 and 30),
  goal_minutes  int not null default 10 check (goal_minutes between 1 and 60),
  voice         boolean not null default true,
  voice_rate    double precision not null default 1 check (voice_rate between 0.5 and 1.5)
);
