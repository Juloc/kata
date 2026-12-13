// Stopgap: learning module, to be handed to base when piano needs it.
using System.Text;
using System.Text.RegularExpressions;

namespace Kata.Logic.Learning;

public enum ExerciseKind { WordTranslation, SentenceTranslation, Cloze, Listening }

public enum ResponseMode { Presentation, MultipleChoice, Typed }

/// <summary>A choice with the hint that is shown beside it before the answer.</summary>
public sealed record ExerciseOption(string Text, string? Hint = null);

/// <summary>What a person sees of an exercise before answering, and what counts as the answer.</summary>
public sealed record ExerciseTask(
    ExerciseKind Kind,
    ResponseMode Mode,
    string PromptLanguage,
    string AnswerLanguage,
    string VisiblePrompt,
    string ExpectedAnswer,
    IReadOnlyList<string> AcceptedAnswers,
    IReadOnlyList<ExerciseOption> Options,
    string? ExampleSentence = null,
    string? SourceSentence = null,
    string? VisibleTargetTemplate = null,
    string? AudioText = null,
    string? AudioLocale = null,
    string? SourceText = null,
    string? TargetText = null);

public sealed record ExerciseSafetyResult(bool IsSafe, IReadOnlyList<string> Errors);

/// <summary>The answer must never be visible beforehand. Errors are stable codes, a page maps them to texts.</summary>
public static partial class ExerciseSafety
{
    public const string MissingAnswer = "safety.answer-missing";
    public const string NoAcceptedAnswer = "safety.no-accepted-answer";
    public const string ExpectedNotAccepted = "safety.expected-not-accepted";
    public const string PresentationTexts = "safety.presentation-texts-missing";
    public const string SameLanguages = "safety.same-languages";
    public const string AnswerInPrompt = "safety.answer-in-prompt";
    public const string AnswerInTemplate = "safety.answer-in-template";
    public const string AnswerInChoiceHint = "safety.answer-in-choice-hint";
    public const string AnswerInSentence = "safety.answer-in-sentence";
    public const string ClozeNeedsSentence = "safety.cloze-needs-sentence";
    public const string ClozeNeedsGap = "safety.cloze-needs-gap";
    public const string NeedFourOptions = "safety.need-four-options";
    public const string AnswerNotInOptions = "safety.answer-not-in-options";
    public const string AlternativeAsDistractor = "safety.alternative-as-distractor";
    public const string ListeningNeedsAudio = "safety.listening-needs-audio";
    public const string TranscriptInPrompt = "safety.transcript-in-prompt";

    public static ExerciseSafetyResult Validate(ExerciseTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var errors = new List<string>();
        void Add(string code) { if (!errors.Contains(code)) errors.Add(code); }

        if (string.IsNullOrWhiteSpace(task.ExpectedAnswer)) Add(MissingAnswer);
        if (task.AcceptedAnswers.Count == 0) Add(NoAcceptedAnswer);
        // the answer that is shown must be one that counts when typed
        else if (!string.IsNullOrWhiteSpace(task.ExpectedAnswer) && !task.AcceptedAnswers.Any(a => Equivalent(a, task.ExpectedAnswer))) Add(ExpectedNotAccepted);

        if (task.Mode == ResponseMode.Presentation)
        {
            if (string.IsNullOrWhiteSpace(task.SourceText) || string.IsNullOrWhiteSpace(task.TargetText)) Add(PresentationTexts);
            return Result(errors);
        }

        if (string.Equals(task.PromptLanguage, task.AnswerLanguage, StringComparison.OrdinalIgnoreCase)
            && task.Kind is ExerciseKind.WordTranslation or ExerciseKind.SentenceTranslation)
            Add(SameLanguages);

        var answers = task.AcceptedAnswers.Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
        if (!string.IsNullOrWhiteSpace(task.ExpectedAnswer)) answers.Add(task.ExpectedAnswer);

        foreach (var answer in answers)
        {
            if (ContainsWholeAnswer(task.VisiblePrompt, answer)) Add(AnswerInPrompt);
            if (ContainsWholeAnswer(task.VisibleTargetTemplate, answer)) Add(AnswerInTemplate);
            if (ContainsWholeAnswer(task.ExampleSentence, answer)) Add(AnswerInSentence);
            foreach (var option in task.Options)
                if (ContainsWholeAnswer(option.Hint, answer)) Add(AnswerInChoiceHint);
        }

        if (task.Kind == ExerciseKind.Cloze)
        {
            if (string.IsNullOrWhiteSpace(task.SourceSentence)) Add(ClozeNeedsSentence);
            if (string.IsNullOrWhiteSpace(task.VisibleTargetTemplate) || !task.VisibleTargetTemplate.Contains("___", StringComparison.Ordinal))
                Add(ClozeNeedsGap);
        }

        if (task.Mode == ResponseMode.MultipleChoice)
        {
            var texts = task.Options.Select(o => o.Text).ToArray();
            var distinct = texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(Normalize).Distinct(StringComparer.Ordinal).Count();
            if (texts.Length != 4 || distinct != 4) Add(NeedFourOptions);
            if (!texts.Any(t => Equivalent(t, task.ExpectedAnswer))) Add(AnswerNotInOptions);
            foreach (var t in texts.Where(t => !Equivalent(t, task.ExpectedAnswer)))
                if (task.AcceptedAnswers.Any(a => Equivalent(t, a))) Add(AlternativeAsDistractor);
        }

        if (task.Kind == ExerciseKind.Listening)
        {
            if (string.IsNullOrWhiteSpace(task.AudioText) || string.IsNullOrWhiteSpace(task.AudioLocale)) Add(ListeningNeedsAudio);
            if (ContainsWholeAnswer(task.VisiblePrompt, task.AudioText)) Add(TranscriptInPrompt);
        }

        return Result(errors);
    }

    /// <summary>True when the answer stands in the text as whole words (so "an" is not found in "land").</summary>
    public static bool ContainsWholeAnswer(string? visibleText, string? answer)
    {
        var haystack = Normalize(visibleText);
        var needle = Normalize(answer);
        if (haystack.Length == 0 || needle.Length == 0) return false;
        return $" {haystack} ".Contains($" {needle} ", StringComparison.Ordinal);
    }

    public static bool Equivalent(string? left, string? right) => string.Equals(Normalize(left), Normalize(right), StringComparison.Ordinal);

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = TextFold.Nfkc(value).ToLowerInvariant();
        text = NonWord().Replace(text, " ");
        return Spaces().Replace(text, " ").Trim();
    }

    private static ExerciseSafetyResult Result(List<string> errors) => new(errors.Count == 0, errors);

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonWord();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
