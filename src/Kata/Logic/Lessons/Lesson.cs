using Kata.Logic.Learning;

namespace Kata.Logic.Lessons;

/// <summary>A word of a lesson: the Indonesian text and its German meaning. <c>Free</c> marks a text the starter words do not hold (the test then does not look it up).</summary>
public sealed record LessonWord(string Id, string De, bool Free = false);

/// <summary>
/// One step of a lesson. <c>see</c>: words with a speaker and a note. <c>hear</c>: only the speaker, choose the meaning from four. <c>choose</c>: the Indonesian word is shown, choose the meaning from four.
/// <c>type</c>: the German meaning is shown, type the Indonesian word. The answer of a question step is never in what the person sees before answering (<see cref="ExerciseSafety"/>).
/// </summary>
public sealed record LessonStep(string Kind, string? NoteKey, IReadOnlyList<LessonWord>? Words, string? Id, string? De, IReadOnlyList<string>? Distractors)
{
    public const string See = "see", Hear = "hear", Choose = "choose", Type = "type";

    public bool IsQuestion => Kind is Hear or Choose or Type;

    /// <summary>The four choices of a hear or choose step, the right one at a place that changes from step to step (the same on every request).</summary>
    public IReadOnlyList<string> Options(int stepIndex)
    {
        var list = new List<string>(Distractors ?? []);
        list.Insert(stepIndex % 4 > list.Count ? list.Count : stepIndex % 4, De ?? "");
        return list;
    }

    /// <summary>The step as an exercise, so the safety check of the learning logic can look at it.</summary>
    public ExerciseTask ToTask(int stepIndex) => Kind switch
    {
        Hear => new ExerciseTask(ExerciseKind.Listening, ResponseMode.MultipleChoice, "id", "de", "", De!, [De!], [.. Options(stepIndex).Select(o => new ExerciseOption(o))], AudioText: Id, AudioLocale: "id-ID"),
        Choose => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.MultipleChoice, "id", "de", Id!, De!, [De!], [.. Options(stepIndex).Select(o => new ExerciseOption(o))]),
        Type => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.Typed, "de", "id", De!, Id!, [Id!], []),
        _ => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.Presentation, "id", "de", "", Words?[0].De ?? "", [Words?[0].De ?? ""], [], SourceText: Words?[0].Id, TargetText: Words?[0].De),
    };
}

public sealed record Lesson(string Slug, string TitleKey, int Minutes, IReadOnlyList<LessonStep> Steps);
