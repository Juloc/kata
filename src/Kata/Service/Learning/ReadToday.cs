using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>Today's numbers of the person (one trip): cards due, new words still allowed today, answers and minutes today, the goal, and the learning days of the last 35 days. A day is a UTC day.</summary>
[NoTool("the numbers of today are shown on a page of the app")]
public sealed class ReadToday : Service<None, TodayNumbers>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<TodayNumbers>> Run(Call<None> c)
    {
        var now = DateTimeOffset.UtcNow;
        var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var batch = c.Sql.Batch();
        var settings = batch.Add("select new_per_day, goal_minutes from learner_settings where user_id = $1", r => (r.GetInt32(0), r.GetInt32(1)), c.UserId);
        var due = batch.Add("select count(*)::int from cards where user_id = $1 and skill = 'write' and due_at <= $2", r => r.GetInt32(0), c.UserId, now);
        var started = batch.Add(TodaySql.NewToday, r => r.GetInt32(0), c.UserId, dayStart);
        var unseen = batch.Add(TodaySql.UnseenWords, r => r.GetGuid(0), c.UserId, LearnerSettings.MaxNewPerDay);
        var today = batch.Add("select count(*)::int, coalesce(sum(ms), 0)::bigint from reviews where user_id = $1 and reviewed_at >= $2", r => (r.GetInt32(0), r.GetInt64(1)), c.UserId, dayStart);
        var days = batch.Add("select distinct (reviewed_at at time zone 'UTC')::date from reviews where user_id = $1 and reviewed_at >= $2 order by 1", r => r.GetFieldValue<DateOnly>(0), c.UserId, dayStart.AddDays(-34));
        await batch.RunAsync(c.Ct);

        var (perDay, goal) = settings.Items.Count == 1 ? settings.Items[0] : (LearnerSettings.DefaultNewPerDay, LearnerSettings.DefaultGoalMinutes);
        var newLeft = Math.Min(unseen.Items.Count, Math.Max(0, perDay - started.Items[0]));
        return new TodayNumbers(due.Items[0], newLeft, today.Items[0].Item1, (int)Math.Round(today.Items[0].Item2 / 60000d), goal, days.Items);
    }
}
