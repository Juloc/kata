using Kata.Logic.Learning;

namespace Kata.Tests.Learning;

public sealed class ExerciseSafetyTests
{
    private static ExerciseTask Task(
        ExerciseKind kind = ExerciseKind.WordTranslation, ResponseMode mode = ResponseMode.MultipleChoice,
        string prompt = "rumah", string expected = "das Haus", string[]? accepted = null,
        ExerciseOption[]? options = null, string? example = null, string? source = "Itu rumah saya.", string? template = null,
        string promptLang = "id", string answerLang = "de") => new(
        kind, mode, promptLang, answerLang, prompt, expected, accepted ?? ["das Haus"],
        options ?? [new("das Haus"), new("die Tür"), new("das Buch"), new("der Baum")],
        example, source, template);

    [Fact]
    public void SafeExerciseIsAccepted()
    {
        var r = ExerciseSafety.Validate(Task(example: "Das ist mein Zuhause."));
        Assert.True(r.IsSafe, string.Join(",", r.Errors));
    }

    [Fact]
    public void AnswerInPromptIsRejected()
    {
        var r = ExerciseSafety.Validate(Task(prompt: "Alle kommen außer Rina.", expected: "außer", accepted: ["außer"],
            options: [new("außer"), new("wegen"), new("gegen"), new("trotz")]));
        Assert.False(r.IsSafe);
        Assert.Contains(ExerciseSafety.AnswerInPrompt, r.Errors);
    }

    [Fact]
    public void AnswerInChoiceHintIsRejected()
    {
        var r = ExerciseSafety.Validate(Task(options: [new("das Haus"), new("die Tür", "nicht das Haus"), new("das Buch"), new("der Baum")]));
        Assert.Contains(ExerciseSafety.AnswerInChoiceHint, r.Errors);
    }

    [Fact]
    public void AnswerInExampleSentenceIsRejected()
    {
        var r = ExerciseSafety.Validate(Task(example: "Das Haus ist alt."));
        Assert.False(r.IsSafe);
        Assert.Contains(ExerciseSafety.AnswerInSentence, r.Errors);
    }

    [Fact]
    public void PartOfAWordIsNotTheAnswer()
    {
        // "an" must not be found in "Land"
        var r = ExerciseSafety.Validate(Task(prompt: "negara", expected: "an", accepted: ["an"], example: "Das Land ist groß.",
            options: [new("an"), new("auf"), new("in"), new("zu")]));
        Assert.True(r.IsSafe, string.Join(",", r.Errors));
    }

    [Fact]
    public void ClozeNeedsGapAndFullSentence()
    {
        var r = ExerciseSafety.Validate(Task(kind: ExerciseKind.Cloze, template: "Das ist mein Zuhause.", source: null));
        Assert.Contains(ExerciseSafety.ClozeNeedsGap, r.Errors);
        Assert.Contains(ExerciseSafety.ClozeNeedsSentence, r.Errors);
    }

    [Fact]
    public void AnswerInGapTemplateIsRejected()
    {
        var r = ExerciseSafety.Validate(Task(kind: ExerciseKind.Cloze, template: "Das Haus ist ___."));
        Assert.Contains(ExerciseSafety.AnswerInTemplate, r.Errors);
    }

    [Fact]
    public void AcceptedAlternativeCannotBeDistractor()
    {
        var r = ExerciseSafety.Validate(Task(accepted: ["das Haus", "Haus"],
            options: [new("das Haus"), new("Haus"), new("die Tür"), new("das Buch")]));
        Assert.Contains(ExerciseSafety.AlternativeAsDistractor, r.Errors);
    }

    [Fact]
    public void ChoicesNeedFourDistinctWithTheAnswer()
    {
        var r = ExerciseSafety.Validate(Task(options: [new("die Tür"), new("die Tür"), new("das Buch"), new("der Baum")]));
        Assert.Contains(ExerciseSafety.NeedFourOptions, r.Errors);
        Assert.Contains(ExerciseSafety.AnswerNotInOptions, r.Errors);
    }

    [Fact]
    public void TranslationNeedsTwoLanguages()
    {
        var r = ExerciseSafety.Validate(Task(promptLang: "de", answerLang: "DE"));
        Assert.Contains(ExerciseSafety.SameLanguages, r.Errors);
    }

    [Fact]
    public void ListeningTranscriptInPromptIsRejected()
    {
        var t = Task(kind: ExerciseKind.Listening, mode: ResponseMode.Typed, prompt: "Schreibe: rumah", options: []) with { AudioText = "rumah", AudioLocale = "id-ID" };
        Assert.Contains(ExerciseSafety.TranscriptInPrompt, ExerciseSafety.Validate(t).Errors);
    }

    [Fact]
    public void MissingAnswerIsRejected()
    {
        var r = ExerciseSafety.Validate(Task(expected: " ", accepted: []));
        Assert.Contains(ExerciseSafety.MissingAnswer, r.Errors);
        Assert.Contains(ExerciseSafety.NoAcceptedAnswer, r.Errors);
    }

    [Fact]
    public void TheShownAnswerMustBeAmongTheAcceptedOnes()
    {
        var r = ExerciseSafety.Validate(Task(expected: "das Haus", accepted: ["Gebäude"], options: [new("das Haus"), new("die Tür"), new("das Buch"), new("der Baum")]));
        Assert.False(r.IsSafe);
        Assert.Contains(ExerciseSafety.ExpectedNotAccepted, r.Errors);
    }
}
