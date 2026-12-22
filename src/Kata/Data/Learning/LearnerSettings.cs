using System.Text.Json.Serialization;
using Base.Core;

namespace Kata.Learning;

/// <summary>A person's settings for learning. <see cref="Check"/> names every wrong field at once (FORM-02).</summary>
public sealed record LearnerSettings(int NewPerDay = LearnerSettings.DefaultNewPerDay, int GoalMinutes = LearnerSettings.DefaultGoalMinutes, bool Voice = true, double VoiceRate = 1.0)
{
    public const int DefaultNewPerDay = 10, DefaultGoalMinutes = 10, MaxNewPerDay = 30;

    /// <summary>Null when fine, else the error naming each wrong field (<c>new_per_day</c>, <c>goal_minutes</c>, <c>voice_rate</c>).</summary>
    public Error? Check()
    {
        var v = new Validator();
        v.Int("new_per_day", NewPerDay, 1, 30);
        v.Int("goal_minutes", GoalMinutes, 1, 60);
        if (double.IsNaN(VoiceRate) || VoiceRate < 0.5 || VoiceRate > 1.5) v.Fail("voice_rate", Validator.OutOfRange);
        return v.Error;
    }
}

/// <summary>What a save changes: a field that is left out stays as stored, so a caller that names only the voice never resets the rest.</summary>
public sealed record LearnerSettingsChange(int? NewPerDay = null, int? GoalMinutes = null, bool? Voice = null, double? VoiceRate = null)
{
    public LearnerSettings On(LearnerSettings s) => new(NewPerDay ?? s.NewPerDay, GoalMinutes ?? s.GoalMinutes, Voice ?? s.Voice, VoiceRate ?? s.VoiceRate);

    /// <summary>As <see cref="LearnerSettings.Check"/>, for the fields that are given.</summary>
    public Error? Check() => On(new LearnerSettings()).Check();
}

/// <summary>A card of one person as stored: the memory state of one word.</summary>
public sealed record CardRow(Guid Id, Guid Word, double Difficulty, double Stability, DateTimeOffset Due, int Reps, int Lapses, DateTimeOffset? LastReview);

/// <summary>What one review did, as the caller needs it: the rating that counted, whether the answer was right, the next due time, and whether this was a repeat of an id that was already written.</summary>
public sealed record ReviewOutcome(Kata.Logic.Learning.Rating Rating, bool Correct, DateTimeOffset Due, bool Repeated)
{
    /// <summary>The review this call wrote (what <c>undo_review</c> takes); none for a repeat, which wrote nothing, so undoing that call can never take something back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Guid Id { get; init; }
}

/// <summary>A word with the Indonesian answers that count, as an exercise needs it.</summary>
public sealed record WordWithAnswers(Guid Id, string Indonesian, string German, string? Topic, string PartOfSpeech, string Primary, IReadOnlyList<string> Accepted);
