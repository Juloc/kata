-- The words of Kata: content shared by everybody who uses the app (no owner; a person's own learning data comes in the learning step).
create table sources (
  key          text primary key,
  name         text not null,
  licence      text not null,
  url          text,
  attribution  text not null
);
-- the starter words (the editors' list, CC BY 4.0); the licence text is content/starter/LICENSE.md
insert into sources (key, name, licence, url, attribution)
values ('kata-starter', 'Kata starter words', 'CC BY 4.0', 'https://creativecommons.org/licenses/by/4.0/', 'Kata Starterredaktion');

create table topics (
  slug     text primary key,
  name_de  text not null,
  name_en  text not null,
  position int  not null default 0
);

create table words (
  id              uuid primary key,
  -- the id the content file gives the word (core-0001): the import finds a word again by it, so it never makes one twice
  external_id     text not null unique,
  indonesian      text not null,
  german          text not null,
  part_of_speech  text not null default '',
  topic           text references topics (slug),
  difficulty      int  not null default 1 check (difficulty between 1 and 3),
  register        text not null default 'neutral',
  note            text not null default '',
  source          text not null references sources (key),
  status          text not null default 'published' check (status in ('published', 'draft', 'retired'))
);
create index words_topic_idx on words (topic, indonesian);

-- the Indonesian answers that count for a word; the primary one is shown
create table word_answers (
  id          bigint generated always as identity primary key,
  word        uuid not null references words (id) on delete cascade,
  text        text not null,
  normalized  text not null,
  is_primary  boolean not null default false,
  unique (word, normalized)
);
create unique index word_answers_primary_idx on word_answers (word) where is_primary;

-- how a word is made from its base (me-, ber-, -kan ...): the few entries that have it
create table word_forms (
  id        bigint generated always as identity primary key,
  word      uuid not null references words (id) on delete cascade,
  form      text not null,
  kind      text not null default '',
  base_word text not null default '',
  prefix    text not null default '',
  suffix    text not null default '',
  meaning   text not null default '',
  unique (word, form)
);
