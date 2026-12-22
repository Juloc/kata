namespace Kata.Learning;

internal static class TodaySql
{
    /// <summary>$1 person, $2 start of the day: how many words had their first review today.</summary>
    public const string NewToday = """
        select count(distinct r.card)::int from reviews r
        where r.user_id = $1 and r.reviewed_at >= $2
          and not exists (select 1 from reviews p where p.user_id = $1 and p.card = r.card and p.reviewed_at < $2)
        """;

    /// <summary>How many of the person's last answers the median is taken over, and the time of one answer while there is none with a measured time.</summary>
    public const int MedianOver = 50, DefaultAnswerMs = 20_000;

    /// <summary>$1 person, $2 how many answers, $3 the default: the median time of the person's last answers that were timed (ms above 0), else the default.</summary>
    public const string MedianAnswerMs = """
        select coalesce(percentile_cont(0.5) within group (order by ms), $3)::float8
        from (select ms from reviews where user_id = $1 and ms > 0 order by reviewed_at desc limit $2) last
        """;
}
