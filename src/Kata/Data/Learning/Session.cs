using System.Text.Json.Serialization;
using Base.Core;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>The answer a person gave to a card. <paramref name="WordId"/> is the card (one card per person and word); <paramref name="ClientEventId"/> is the id of <see cref="LearnCard"/> and makes the write happen once.</summary>
public sealed record CheckAnswerInput(Guid WordId, string Given, Guid ClientEventId, int Ms = 0)
{
    public const int MaxMs = 3_600_000, MaxGiven = 200;

    public Error? Check()
    {
        var v = new Validator();
        if (WordId == Guid.Empty) v.Fail("word_id", Validator.Required);
        if (ClientEventId == Guid.Empty) v.Fail("client_event_id", Validator.Required);
        v.OptionalText("given", Given, MaxGiven);
        v.Int("ms", Ms, 0, MaxMs);
        return v.Error;
    }
}

/// <summary>
/// What a check says. For a wrong answer <see cref="RatedAgain"/> is true: the review is written (rating Again) and the card is due at <see cref="AgainDue"/>. For a right answer nothing is written yet; the
/// person rates with Hard, Good or Easy and the three dues are what each would give.
/// </summary>
public sealed record CheckResult(bool Correct, string? TypoHint, string PrimaryAnswer, DateTimeOffset HardDue, DateTimeOffset GoodDue, DateTimeOffset EasyDue, bool RatedAgain, DateTimeOffset? AgainDue)
{
    /// <summary>The review a wrong answer wrote (what <c>undo_review</c> takes); none for a right answer (the rating writes it) and for a repeat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Guid Id { get; init; }
}

/// <summary>The rating of a right answer. <paramref name="Given"/> is the answer again: the server checks it a second time, so a wrong answer can never be rated better than Again.</summary>
public sealed record RateCardInput(Guid WordId, Guid ClientEventId, string Given, Rating Rating, int Ms = 0)
{
    public Error? Check()
    {
        var v = new Validator();
        if (WordId == Guid.Empty) v.Fail("word_id", Validator.Required);
        if (ClientEventId == Guid.Empty) v.Fail("client_event_id", Validator.Required);
        v.OptionalText("given", Given, CheckAnswerInput.MaxGiven);
        v.Int("ms", Ms, 0, CheckAnswerInput.MaxMs);
        if (Rating is not (Rating.Hard or Rating.Good or Rating.Easy)) v.Fail("rating", Validator.NotValid);
        return v.Error;
    }
}

/// <summary>
/// The card to show: no answer is named in it. <see cref="Options"/> has four texts for a choice and none for typing. They are for the page only and never in JSON: the right one of the four is the Indonesian word of the exercise,
/// and what a tool answers never holds it. <see cref="ClientEventId"/> is fresh for this showing and goes back with the answer.
/// </summary>
public sealed record LearnCard(Guid WordId, bool IsNew, string Prompt, ResponseMode Mode, [property: JsonIgnore] IReadOnlyList<string> Options, Guid ClientEventId);

/// <summary>The next card, or <see cref="Done"/> when nothing is left today. <see cref="Left"/> counts the cards of the plan that are still open, this one included.</summary>
public sealed record NextCardResult(bool Done, LearnCard? Card, int Left);

/// <summary>Today's numbers. <see cref="Days"/> are the days (in the person's time zone) with a review in the last 35 days, oldest first. <see cref="AboutMinutes"/> is an estimate for the words that are due or new (0 when there are none).</summary>
public sealed record TodayNumbers(int Due, int New, int DoneToday, int MinutesToday, int GoalMinutes, IReadOnlyList<DateOnly> Days, int AboutMinutes);
