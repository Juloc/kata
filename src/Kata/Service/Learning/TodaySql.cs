namespace Kata.Learning;

internal static class TodaySql
{
    /// <summary>$1 person, $2 start of the day: how many words had their first review today.</summary>
    public const string NewToday = """
        select count(distinct r.card)::int from reviews r
        where r.user_id = $1 and r.reviewed_at >= $2
          and not exists (select 1 from reviews p where p.user_id = $1 and p.card = r.card and p.reviewed_at < $2)
        """;
}
