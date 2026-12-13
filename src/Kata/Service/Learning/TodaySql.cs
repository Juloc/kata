namespace Kata.Learning;

internal static class TodaySql
{
    /// <summary>$1 person, $2 start of the day: how many words had their first review today.</summary>
    public const string NewToday = """
        select count(distinct r.card)::int from reviews r
        where r.user_id = $1 and r.reviewed_at >= $2
          and not exists (select 1 from reviews p where p.user_id = $1 and p.card = r.card and p.reviewed_at < $2)
        """;

    /// <summary>$1 person, $2 at most: the published words the person has no card for, easiest first.</summary>
    public const string UnseenWords = """
        select w.id from words w
        where w.status = 'published' and not exists (select 1 from cards c where c.user_id = $1 and c.word = w.id and c.skill = 'write')
        order by w.difficulty, w.external_id limit $2
        """;
}
