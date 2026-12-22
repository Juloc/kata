namespace Kata.Learning;

/// <summary>Another word, named as the one a problem word was mixed up with.</summary>
public sealed record ConfusedWord(Guid WordId, string Indonesian, string German);

/// <summary>A word the person often gets wrong: how many wrong answers, the day of the last one (the person's time zone) and, when one shows, the word it was confused with.</summary>
public sealed record ProblemWord(Guid WordId, string Indonesian, string German, int Wrong, DateOnly LastWrong, ConfusedWord? ConfusedWith);

/// <summary>How many of the published words have which mark for the person (the marks of <c>list_words</c>); <see cref="New"/> are the words not started.</summary>
public sealed record StrengthCounts(int Strong, int Learning, int Problem, int New)
{
    /// <summary>All published words.</summary>
    public int Total => Strong + Learning + Problem + New;
}

/// <summary>
/// The person's progress. <see cref="Remembered"/> is a share from 0 to 1 and an estimate, null without cards. <see cref="MinutesPerDay"/> is the mean over the last 28 days, <see cref="DaysLearnt"/> the days of them with an answer.
/// <see cref="MinutesByDay"/> are those 28 days, oldest first, today last; <see cref="DueByDay"/> are the cards due on each of 7 days, today first. <see cref="Problems"/> are worst first.
/// </summary>
public sealed record ProgressNumbers(int WordsLearnt, double? Remembered, double MinutesPerDay, int DaysLearnt, IReadOnlyList<ProblemWord> Problems,
    IReadOnlyList<double> MinutesByDay, StrengthCounts Strength, IReadOnlyList<int> DueByDay);
