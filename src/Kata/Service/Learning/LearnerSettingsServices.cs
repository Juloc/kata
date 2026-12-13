using Base.Core;
using Base.Service;

namespace Kata.Learning;

/// <summary>The person's settings for learning; the defaults (10 new words, 10 minutes, voice on at the normal rate) until they save.</summary>
[NoTool("the settings are a page of the app")]
public sealed class ReadLearnerSettings : Service<None, LearnerSettings>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<LearnerSettings>> Run(Call<None> c)
    {
        var rows = await c.Sql.QueryAsync("select new_per_day, goal_minutes, voice, voice_rate from learner_settings where user_id = $1",
            r => new LearnerSettings(r.GetInt32(0), r.GetInt32(1), r.GetBoolean(2), r.GetDouble(3)), c.Ct, c.UserId);
        return rows.Count == 1 ? rows[0] : new LearnerSettings();
    }
}

/// <summary>Saves the person's settings. Every wrong field is named at once: <c>new_per_day</c> 1 to 30, <c>goal_minutes</c> 1 to 60, <c>voice_rate</c> 0.5 to 1.5.</summary>
[NoTool("the settings are a page of the app")]
public sealed class SaveLearnerSettings : Service<LearnerSettings, LearnerSettings>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write");

    protected override Error? Validate(LearnerSettings input) => input.Check();

    protected override async ValueTask<Result<LearnerSettings>> Run(Call<LearnerSettings> c)
    {
        await c.Tx.ExecAsync("""
            insert into learner_settings (user_id, new_per_day, goal_minutes, voice, voice_rate) values ($1, $2, $3, $4, $5)
            on conflict (user_id) do update set new_per_day = excluded.new_per_day, goal_minutes = excluded.goal_minutes, voice = excluded.voice, voice_rate = excluded.voice_rate
            """, c.Ct, c.UserId, c.In.NewPerDay, c.In.GoalMinutes, c.In.Voice, c.In.VoiceRate);
        return c.In;
    }
}
