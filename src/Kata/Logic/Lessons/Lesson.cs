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

    /// <summary>
    /// The four choices of a hear or choose step in an order that comes from a stable hash of the lesson, the word and each choice: the same on every request and every start, and without a pattern
    /// (the right one is not at a place that follows from the number of the step).
    /// </summary>
    public IReadOnlyList<string> Options(string slug) =>
        [.. new[] { De ?? "" }.Concat(Distractors ?? []).OrderBy(o => Hash(slug + "|" + Id + "|" + o))];

    private static ulong Hash(string text) => BitConverter.ToUInt64(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    /// <summary>The step as an exercise, so the safety check of the learning logic can look at it.</summary>
    public ExerciseTask ToTask(string slug) => Kind switch
    {
        Hear => new ExerciseTask(ExerciseKind.Listening, ResponseMode.MultipleChoice, "id", "de", "", De!, [De!], [.. Options(slug).Select(o => new ExerciseOption(o))], AudioText: Id, AudioLocale: "id-ID"),
        Choose => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.MultipleChoice, "id", "de", Id!, De!, [De!], [.. Options(slug).Select(o => new ExerciseOption(o))]),
        Type => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.Typed, "de", "id", De!, Id!, [Id!], []),
        _ => new ExerciseTask(ExerciseKind.WordTranslation, ResponseMode.Presentation, "id", "de", "", Words?[0].De ?? "", [Words?[0].De ?? ""], [], SourceText: Words?[0].Id, TargetText: Words?[0].De),
    };
}

public sealed record Lesson(string Slug, string TitleKey, int Minutes, IReadOnlyList<LessonStep> Steps);
