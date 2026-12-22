-- Rows for the walkthrough (tools/walkthrough.sh): run once in its throwaway database, after the test account exists.
-- Made-up data only (SEC-06). Every list and table is walked with rows in it, one title long enough to wrap on a phone, and notes on some.

-- Three more people for the people pages: one active, one blocked, one invited who has no link any more (a link is a secret nobody can write into a file). Made-up names, no password and no key that anybody could use.
insert into users (id, name, password_hash, totp_secret, totp_confirmed, roles, state) values
  ('00000000-0000-7000-8000-0000000000a1', 'ines', '', '', true, array['member'], 'active'),
  ('00000000-0000-7000-8000-0000000000a2', 'noor', '', '', true, array['viewer'], 'blocked'),
  ('00000000-0000-7000-8000-0000000000a3', 'omar', '', '', false, array['member'], 'invited');

-- What this app is connected to (CONTRACT-03, the asking half; the page /settings/connect): the hub (with the sign-in client and the AI connection its connect made) and another app. Made-up names and addresses; no key (the hub's key is the hub's setting).
insert into app_connections (id, origin, kind, name, base_url, key_sealed, scopes, app_id, signin_issuer, ai_base, linked_at) values
  ('00000000-0000-7000-8000-0000000000d1', 'https://hub.example', 'hub', 'hub.example', 'https://hub.example', null, array['ai', 'signin'], 'app-seed-1', 'https://hub.example', 'https://ai.example', now() - interval '2 days'),
  ('00000000-0000-7000-8000-0000000000d2', 'https://notes.example', 'app', 'notes.example', 'https://notes.example', null, array['notes.read'], 'app-seed-2', null, null, now() - interval '5 hours');

-- Four access tokens for the page of the tokens (1.3): a live one with all rights that was used, a live read-only one made by the administrator for another person, one that has ended, one that was taken back. Made-up names; the hashes are filler no token hashes to.
insert into access_tokens (id, user_id, name, hash, read_only, created_at, created_by, expires_at, last_used_at, revoked_at)
select t.id::uuid, coalesce(t.person_id, u.id), t.name, 'seed-filler-hash-not-a-token-' || t.n, t.read_only, now() - interval '20 days', u.id, now() + t.ends, t.used, t.revoked
from (values
  (1, '00000000-0000-7000-8000-0000000000e1', null::uuid, 'Claude on the laptop, with a name long enough to wrap on a phone', false, interval '70 days', now() - interval '3 hours', null::timestamptz),
  (2, '00000000-0000-7000-8000-0000000000e2', '00000000-0000-7000-8000-0000000000a1'::uuid, 'Reading list sync', true, interval '160 days', null::timestamptz, null::timestamptz),
  (3, '00000000-0000-7000-8000-0000000000e3', null::uuid, 'Old script', false, interval '-2 days', now() - interval '12 days', null::timestamptz),
  (4, '00000000-0000-7000-8000-0000000000e4', null::uuid, 'Test token', true, interval '30 days', null::timestamptz, now() - interval '1 day')
) as t(n, id, person_id, name, read_only, ends, used, revoked)
cross join (select id from users order by created_at limit 1) as u;

-- Notifications of the first person (SHELL-05, decision 399): three apps, one read, a warning and a danger one, a link and one without, one long body, so the page, the centre and the sheet are walked with a list in it. Made-up text.
insert into notifications (user_id, app, kind, title, body, link, level, created_at, read_at)
select u.id, t.app, t.kind, t.title, t.body, t.link, t.level, now() - t.ago, t.read_at
from (select id from users order by created_at limit 1) as u, (values
  ('kata', 'word.learned', 'One word learned', 'Well done.', '/', 'ok', interval '5 minutes', null::timestamptz),
  ('kata', 'backup.late', 'The backup is late', 'It has not run since yesterday evening; a long line so the row has to wrap on a phone and still reads well.', '/settings', 'warn', interval '3 hours', null),
  ('calendar', 'sync.failed', 'The calendar could not be read', 'The address answered with an error.', 'https://calendar.example/status', 'danger', interval '1 day', null),
  ('notes', 'note.shared', 'A note was shared with you', '', null, 'info', interval '2 days', now() - interval '1 day')
) as t(app, kind, title, body, link, level, ago, read_at);

-- Learning of the first person (slice 4b): three cards of starter words that are due, with reviews on earlier days and one today, so Heute shows reviews, a ring and learning days, and Lernen has cards to walk. The starter words exist after the app's start. Made-up values.
insert into cards (id, user_id, word, due_at, difficulty, stability, reps, lapses, state, last_review_at)
select ('00000000-0000-7000-8000-0000000001' || lpad(w.n::text, 2, '0'))::uuid, u.id, w.id, now() - interval '1 day', 5, 3, 2, 0, 'review', now() - interval '4 days'
from (select id from users order by created_at limit 1) as u,
     (select id, row_number() over (order by indonesian, id) as n from words limit 3) as w;

insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
select ('00000000-0000-7000-8000-0000000002' || lpad((c.n * 10 + d.ago)::text, 2, '0'))::uuid, c.user_id, c.id, ('00000000-0000-7000-8000-0000000003' || lpad((c.n * 10 + d.ago)::text, 2, '0'))::uuid, 3, '', true, 120000, now() - make_interval(days => d.ago), 'fsrs'
from (select id, user_id, row_number() over (order by id) as n from cards where id::text like '00000000-0000-7000-8000-0000000001%') as c,
     (values (0), (1), (3), (6), (9)) as d(ago);

-- A filled progress page (/progress) for the same person: cards of further starter words in all strengths, due over the next week, and answers over the last 28 days, some days without one, with a few words often wrong and mixed up with another word. Made-up values.
insert into cards (id, user_id, word, due_at, difficulty, stability, reps, lapses, state, last_review_at)
select ('00000000-0000-7000-8000-0000000004' || lpad(w.n::text, 2, '0'))::uuid, u.id, w.id,
       now() + make_interval(days => (w.n * w.n % 7)::int), 5,
       case when w.n % 3 = 0 then 1 else 12 end, 5, case when w.n <= 8 then 6 else 0 end,
       case when w.n % 3 = 0 then 'learning' else 'review' end, now() - make_interval(days => (w.n % 5)::int)
from (select id from users order by created_at limit 1) as u,
     (select id, row_number() over (order by indonesian, id) as n from words) as w
where w.n between 4 and 60;

-- right answers: the time of the day in one answer, so the minutes differ and some days are over the daily goal
insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
select gen_random_uuid(), c.user_id, c.id, gen_random_uuid(), 3, '', true, (4 + d.ago * 7 % 11) * 60000, now() - make_interval(days => d.ago), 'fsrs'
from (select id, user_id from cards where id = '00000000-0000-7000-8000-000000000409') as c,
     generate_series(0, 27) as d(ago)
where d.ago not in (4, 11, 12, 20);

-- wrong answers: five words, the first four answered twice and more with the answer of another word
insert into reviews (id, user_id, card, client_event_id, rating, given_answer, correct, ms, reviewed_at, scheduler)
select gen_random_uuid(), c.user_id, c.id, gen_random_uuid(), 1,
       case when t.other is not null and g.i <= 2 then (select a.text from word_answers a join (select id, row_number() over (order by indonesian, id) as n from words) w on w.id = a.word where w.n = t.other and a.is_primary limit 1) else '' end,
       false, 0, now() - make_interval(days => t.ago, mins => g.i), 'fsrs'
from (values (4, 6, 20, 0), (5, 4, 21, 1), (6, 4, null, 2), (7, 3, 22, 3), (8, 3, 23, 8)) as t(n, times, other, ago)
join cards c on c.id = ('00000000-0000-7000-8000-0000000004' || lpad(t.n::text, 2, '0'))::uuid
cross join lateral generate_series(1, t.times) as g(i);

-- Two lessons finished (Heute shows tiles that are done and one that is new).
insert into lesson_done (user_id, slug)
select u.id, s.slug from (select id from users order by created_at limit 1) as u, (values ('aussprache'), ('zahlen')) as s(slug);
