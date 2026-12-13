using Kata.Logic.Learning;

namespace Kata.Tests.Learning;

public sealed class FsrsTests
{
    private static readonly DateTimeOffset Time = new(2026, 7, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SchedulerIsDeterministicAndSeparatesRatings()
    {
        // taken over from the old app's SchedulerIsDeterministicAndSeparatesRatings
        var state = new CardState(Stability: 2, Difficulty: 5, Due: Time, Lapses: 0, Reps: 2, LastReviewed: Time.AddDays(-2));
        var first = Fsrs.Review(state, Rating.Good, Time);
        var second = Fsrs.Review(state, Rating.Good, Time);
        var again = Fsrs.Review(state, Rating.Again, Time);
        Assert.Equal(first, second);
        Assert.True(first.Due > again.Due);
        Assert.True(first.Stability > again.Stability);
    }

    [Fact]
    public void NewCardsReceiveKnownGoldenMasterIntervals()
    {
        // taken over exactly from the old app's NewCardsReceiveKnownGoldenMasterIntervals
        var state = CardState.New(Time);
        var good = Fsrs.Review(state, Rating.Good, Time);
        var easy = Fsrs.Review(state, Rating.Easy, Time);
        Assert.Equal(2.4d, good.Stability);
        Assert.Equal(4.85d, good.Difficulty);
        Assert.Equal(5.8d, easy.Stability);
        Assert.Equal(4.35d, easy.Difficulty);
    }

    [Fact]
    public void AgainDueAfterTenMinutesAndCountsLapseOnlyForKnownCards()
    {
        var fresh = Fsrs.Review(CardState.New(Time), Rating.Again, Time);
        Assert.Equal(Time.AddMinutes(10), fresh.Due);
        Assert.Equal(0, fresh.Lapses);
        Assert.Equal(1, fresh.Reps);

        var known = new CardState(3, 5, Time, 0, 3, Time.AddDays(-3));
        var lapsed = Fsrs.Review(known, Rating.Again, Time);
        Assert.Equal(1, lapsed.Lapses);
        Assert.Equal(4, lapsed.Reps);
        Assert.Equal(Time, lapsed.LastReviewed);
    }

    [Fact]
    public void NewCardGoodIsDueInAboutTwoPointFourDays()
    {
        var good = Fsrs.Review(CardState.New(Time), Rating.Good, Time);
        Assert.Equal(Time.AddDays(2.4d), good.Due);
    }

    [Fact]
    public void DifficultyStaysBetweenOneAndTen()
    {
        var high = Fsrs.Review(new CardState(1, 9.8, Time, 0, 2, Time), Rating.Again, Time);
        Assert.Equal(10d, high.Difficulty);
        var low = Fsrs.Review(new CardState(1, 1.2, Time, 0, 2, Time), Rating.Easy, Time);
        Assert.Equal(1d, low.Difficulty);
    }
}
