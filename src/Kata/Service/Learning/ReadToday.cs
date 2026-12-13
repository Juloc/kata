using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>Today's numbers of the person (one trip): cards due now, new words still allowed today, answers and minutes today, the goal, and the learning days of the last 35 days. A day is a day of the person's own time zone.</summary>
[NoTool("the numbers of today are shown on a page of the app")]
public sealed class ReadToday(Zones zones, TimeProvider clock) : Service<None, TodayNumbers>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<TodayNumbers>> Run(Call<None> c)
    {
        var now = clock.GetUtcNow();
        var zone = zones.For(c.Caller);
        var dayStart = LearnDay.Start(now, zone);
        var batch = c.Sql.Batch();
        var settings = batch.Add("select new_per_day, goal_minutes from learner_settings where user_id = $1", r => (r.GetInt32(0), r.GetInt32(1)), c.UserId);
        var due = batch.Add("select count(*)::int from cards c join words w on w.id = c.word where c.user_id = $1 and c.skill = 'write' and w.status = 'published' and c.due_at <= $2", r => r.GetInt32(0), c.UserId, now);
        var started = batch.Add(TodaySql.NewToday, r => r.GetInt32(0), c.UserId, dayStart);
        var unseen = batch.Add(LearnSql.Unseen, r => LearnSql.Word(r), c.UserId, LearnSql.UnseenScan);
        var today = batch.Add("select count(*)::int, coalesce(sum(ms), 0)::bigint from reviews where user_id = $1 and reviewed_at >= $2", r => (r.GetInt32(0), r.GetInt64(1)), c.UserId, dayStart);
        var days = batch.Add("select distinct (reviewed_at at time zone $3)::date from reviews where user_id = $1 and reviewed_at >= $2 order by 1", r => r.GetFieldValue<DateOnly>(0), c.UserId, LearnDay.Start(now, zone, 34), zone.Id);
        await batch.RunAsync(c.Ct);

        var (perDay, goal) = settings.Items.Count == 1 ? settings.Items[0] : (LearnerSettings.DefaultNewPerDay, LearnerSettings.DefaultGoalMinutes);
        var newLeft = Math.Min(LearnSql.Usable(unseen.Items).Count, Math.Max(0, perDay - started.Items[0]));
        return new TodayNumbers(due.Items[0], newLeft, today.Items[0].Item1, (int)Math.Round(today.Items[0].Item2 / 60000d), goal, days.Items);
    }
}
