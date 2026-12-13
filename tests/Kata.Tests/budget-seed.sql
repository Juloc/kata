-- Rows for the page budget test (PageBudgetTests): run once, before the pages are asked, with the id of the test person as $1.
-- Made-up data only (SEC-06). Every list of the app should have 10 000 rows here, so a page that asks in a loop or draws everything is red.
-- The words are content of the app and have no owner; the 570 starter words are already there from the import, these come on top.
insert into words (id, external_id, indonesian, german, part_of_speech, topic, difficulty, source)
select gen_random_uuid(), 'seed-' || g, 'kata ' || g, 'Wort ' || g, 'Substantiv',
       (select (array_agg(slug order by position))[1 + g % 25] from topics), 1 + g % 3, 'kata-starter'
from generate_series(1, 10000) g
where $1::uuid is not null;
