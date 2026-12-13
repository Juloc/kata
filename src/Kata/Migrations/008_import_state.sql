-- Which version of a content pack was imported last (the SHA-256 of its manifest): the start skips the import when the pack has not changed.
create table import_state (
  pack         text primary key,
  sha256       text not null,
  imported_at  timestamptz not null default now()
);
