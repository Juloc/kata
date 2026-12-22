using System.Text.Json;
using Base.Core;
using Base.Service;
using Npgsql;

namespace Kata.Learning;

/// <summary>The person's settings for learning; the defaults (10 new words, 10 minutes, voice on at the normal rate) until they save.</summary>
[Tool]
public sealed class ReadLearnerSettings : Service<None, LearnerSettings>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    internal static LearnerSettings Map(NpgsqlDataReader r) => new(r.GetInt32(0), r.GetInt32(1), r.GetBoolean(2), r.GetDouble(3));

    protected override async ValueTask<Result<LearnerSettings>> Run(Call<None> c)
    {
        var rows = await c.Sql.QueryAsync("select new_per_day, goal_minutes, voice, voice_rate from learner_settings where user_id = $1", Map, c.Ct, c.UserId);
        return rows.Count == 1 ? rows[0] : new LearnerSettings();
    }
}

/// <summary>
/// Saves the person's settings; what is left out stays as stored. Every wrong field is named at once: <c>new_per_day</c> 1 to 30, <c>goal_minutes</c> 1 to 60, <c>voice_rate</c> 0.5 to 1.5. A call through the tool door records the old and the new values (TOOL-06).
/// </summary>
[Tool]
public sealed class SaveLearnerSettings : Service<LearnerSettingsChange, LearnerSettings>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write");

    protected override Error? Validate(LearnerSettingsChange input) => input.Check();

    protected override async ValueTask<Result<LearnerSettings>> Run(Call<LearnerSettingsChange> c)
    {
        var rows = await c.Tx.QueryAsync("select new_per_day, goal_minutes, voice, voice_rate from learner_settings where user_id = $1 for update", ReadLearnerSettings.Map, c.Ct, c.UserId);
        var before = rows.Count == 1 ? rows[0] : new LearnerSettings();
        var after = c.In.On(before);
        await c.Tx.ExecAsync("""
            insert into learner_settings (user_id, new_per_day, goal_minutes, voice, voice_rate) values ($1, $2, $3, $4, $5)
            on conflict (user_id) do update set new_per_day = excluded.new_per_day, goal_minutes = excluded.goal_minutes, voice = excluded.voice, voice_rate = excluded.voice_rate
            """, c.Ct, c.UserId, after.NewPerDay, after.GoalMinutes, after.Voice, after.VoiceRate);
        if (c.Recording) c.Changed("update", "learner_settings", c.UserId.ToString("D"), JsonSerializer.SerializeToNode(before, JsonSerializerOptions.Web), JsonSerializer.SerializeToNode(after, JsonSerializerOptions.Web));
        return after;
    }
}
