using Kata.Logic.Learning;

namespace Kata.Tests.Learning;

public sealed class SessionOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    private static SessionCard Known(string id, double dueDays, bool problem = false, int lapses = 0, double difficulty = 5) =>
        new(id, new CardState(2, difficulty, Now.AddDays(dueDays), lapses, 3, Now.AddDays(dueDays - 2)), problem);

    private static SessionCard Fresh(string id) => new(id, CardState.New(Now));

    [Fact]
    public void OrderIsOverdueThenDueTodayThenProblemThenNew()
    {
        var cards = new[]
        {
            Fresh("new1"),
            Known("problem", 3, problem: true, lapses: 6),
            Known("today", -0.2),
            Known("overdue", -3),
            Known("later", 5),
        };
        var ids = SessionOrder.Plan(cards, Now).Select(c => c.Id).ToArray();
        Assert.Equal(["overdue", "today", "problem", "new1"], ids);
    }

    [Fact]
    public void NewWordsStopAtTheLimit()
    {
        var cards = Enumerable.Range(1, 25).Select(i => Fresh($"n{i:00}")).ToArray();
        Assert.Equal(10, SessionOrder.Plan(cards, Now).Count);
        Assert.Equal(3, SessionOrder.Plan(cards, Now, newLimit: 3).Count);
        Assert.Empty(SessionOrder.Plan(cards, Now, newLimit: 0));
    }

    [Fact]
    public void OverdueIsSortedOldestFirstAndNothingAppearsTwice()
    {
        var cards = new[]
        {
            Known("a", -2, problem: true), Known("b", -5, problem: true), Known("c", -0.5, problem: true),
        };
        var ids = SessionOrder.Plan(cards, Now).Select(c => c.Id).ToArray();
        Assert.Equal(["b", "a", "c"], ids);
    }

    [Fact]
    public void ProblemWordsGoWorstFirst()
    {
        var cards = new[] { Known("p1", 4, true, lapses: 2), Known("p2", 4, true, lapses: 7), Known("p3", 4, true, lapses: 2, difficulty: 9) };
        Assert.Equal(["p2", "p3", "p1"], SessionOrder.Plan(cards, Now).Select(c => c.Id).ToArray());
    }

    [Fact]
    public void MaxCardsCutsTheSession()
    {
        var cards = new[] { Known("a", -3), Known("b", -2), Fresh("n") };
        Assert.Equal(["a", "b"], SessionOrder.Plan(cards, Now, maxCards: 2).Select(c => c.Id).ToArray());
    }

    [Fact]
    public void FutureCardsAreNotInTheSession()
    {
        Assert.Empty(SessionOrder.Plan([Known("later", 2)], Now));
    }
}
