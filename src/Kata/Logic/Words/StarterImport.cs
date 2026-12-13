using Base.Data;
using Kata.Learning;
using Kata.Logic.Learning;

namespace Kata.Words;

/// <summary>What an import did: how many words there are now behind the pack and how many of them were new.</summary>
public sealed record ImportReport(int Words, int Added, int Topics);

/// <summary>
/// The write of the starter import (SVC-01: it takes the transaction, the caller opens and commits it). Everything of the pack is upserted by <c>external_id</c>, so a second run changes nothing and
/// never makes a word twice. The primary answer is the lemma in the normalized form (<see cref="AnswerCheck.Normalize"/>); the examples of the pack are not read. Content has no owner (DATA-03 names the
/// owner of a person's rows; these rows belong to the app).
/// </summary>
public static class StarterImport
{
    /// <summary>The German names are the pack's; the English ones are Kata's own translation of the 25 topic names, kept by slug.</summary>
    public static readonly IReadOnlyDictionary<string, string> EnglishTopicNames = new Dictionary<string, string>
    {
        ["begrussung"] = "Greetings", ["personen"] = "People", ["familie"] = "Family", ["zahlen"] = "Numbers", ["zeit"] = "Time",
        ["wochentage"] = "Days and months", ["orte"] = "Places", ["zuhause"] = "At home", ["essen"] = "Food", ["trinken"] = "Drinks",
        ["einkaufen"] = "Shopping", ["reisen"] = "Travel", ["verkehr"] = "Traffic", ["schule"] = "School", ["arbeit"] = "Work",
        ["korper"] = "Body", ["gesundheit"] = "Health", ["gefuhle"] = "Feelings", ["wetter"] = "Weather", ["natur"] = "Nature",
        ["verben"] = "Common verbs", ["adjektive"] = "Common adjectives", ["frageworter"] = "Question words", ["prapositionen"] = "Prepositions",
        ["konjunktionen"] = "Conjunctions",
    };

    public static async ValueTask<ImportReport> RunAsync(SqlTx tx, StarterPack pack, CancellationToken ct)
    {
        var source = pack.Source.Key;
        // the source row comes from the migration (name, licence, attribution are the app's); an unknown source stops the import before anything is written
        if (await tx.QueryAsync("select 1 from sources where key = $1", r => r.GetInt32(0), ct, source) is []) throw new InvalidDataException($"The source '{source}' of the starter words is not in the table sources.");

        var position = 0;
        foreach (var t in pack.Topics)
        {
            position++;
            await tx.ExecAsync("""
                insert into topics (slug, name_de, name_en, position) values ($1, $2, $3, $4)
                on conflict (slug) do update set name_de = excluded.name_de, name_en = excluded.name_en, position = excluded.position
                """, ct, t.Slug, t.Name, EnglishTopicNames.GetValueOrDefault(t.Slug, t.Name), position);
        }

        var added = 0;
        foreach (var e in pack.Entries)
        {
            var id = await tx.QueryAsync("""
                insert into words (id, external_id, indonesian, german, part_of_speech, topic, difficulty, register, source)
                values ($1, $2, $3, $4, $5, $6, $7, $8, $9)
                on conflict (external_id) do update set indonesian = excluded.indonesian, german = excluded.german, part_of_speech = excluded.part_of_speech,
                    topic = excluded.topic, difficulty = excluded.difficulty, register = excluded.register, source = excluded.source
                returning id, (xmax = 0)
                """, r => (r.GetGuid(0), r.GetBoolean(1)), ct, Guid.CreateVersion7(), e.ExternalId, e.Lemma, e.German, e.PartOfSpeech ?? "", e.Topic, Math.Clamp(e.Difficulty, 1, 3), e.Register ?? "neutral", source);
            var (wordId, isNew) = id[0];
            if (isNew) added++;
            // the primary answer is the lemma; the alternatives (when a word has some) are further answers that count
            await tx.ExecAsync("update word_answers set is_primary = false where word = $1 and is_primary and normalized <> $2", ct, wordId, AnswerCheck.Normalize(e.Lemma));
            await tx.ExecAsync("""
                insert into word_answers (word, text, normalized, is_primary) values ($1, $2, $3, true)
                on conflict (word, normalized) do update set text = excluded.text, is_primary = true
                """, ct, wordId, e.Lemma.Trim(), AnswerCheck.Normalize(e.Lemma));
            foreach (var alt in e.Alternatives ?? [])
            {
                var n = AnswerCheck.Normalize(alt);
                if (n.Length > 0) await tx.ExecAsync("insert into word_answers (word, text, normalized, is_primary) values ($1, $2, $3, false) on conflict (word, normalized) do nothing", ct, wordId, alt.Trim(), n);
            }
            // an alternative the pack no longer has is removed (the words of the pack are the pack's: the primary answer stays)
            var keep = (e.Alternatives ?? []).Select(a => AnswerCheck.Normalize(a)).Where(n => n.Length > 0).ToArray();
            await tx.ExecAsync("delete from word_answers where word = $1 and not is_primary and normalized <> all($2::text[])", ct, wordId, keep);
            foreach (var f in e.WordForms ?? [])
            {
                if (string.IsNullOrWhiteSpace(f.DerivedForm)) continue;
                await tx.ExecAsync("""
                    insert into word_forms (word, form, kind, base_word, prefix, suffix, meaning) values ($1, $2, $3, $4, $5, $6, $7)
                    on conflict (word, form) do update set kind = excluded.kind, base_word = excluded.base_word, prefix = excluded.prefix, suffix = excluded.suffix, meaning = excluded.meaning
                    """, ct, wordId, f.DerivedForm, f.Function ?? "", f.BaseWord ?? "", f.Prefix ?? "", f.Suffix ?? "", f.Meaning ?? "");
            }
        }
        return new ImportReport(pack.Entries.Length, added, pack.Topics.Length);
    }
}
