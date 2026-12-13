using Kata.Learn;

namespace Kata.Tests;

public class IntervalTextTests
{
    [Theory]
    [InlineData(0, "learn.in_soon", 0)]
    [InlineData(10, "learn.in_minutes", 10)]
    [InlineData(1, "learn.in_minutes_one", 1)]
    [InlineData(180, "learn.in_hours", 3)]
    [InlineData(60, "learn.in_hours_one", 1)]
    [InlineData(1440, "learn.in_days_one", 1)]
    [InlineData(2880, "learn.in_days", 2)]
    [InlineData(43200, "learn.in_months_one", 1)]
    [InlineData(525600 * 2, "learn.in_years", 2)]
    public void Words_fit_the_span(int minutes, string key, int n)
    {
        Assert.Equal((key, n), IntervalText.Of(TimeSpan.FromMinutes(minutes)));
    }
}
