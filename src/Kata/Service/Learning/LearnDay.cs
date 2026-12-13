namespace Kata.Learning;

/// <summary>The day of a person: it starts at midnight in the person's time zone (<c>Zones.For(caller)</c> of the base), not at midnight UTC.</summary>
public static class LearnDay
{
    /// <summary>The start (as an instant) of the local day that is <paramref name="daysBack"/> days before the day of <paramref name="now"/> in <paramref name="zone"/>.</summary>
    public static DateTimeOffset Start(DateTimeOffset now, TimeZoneInfo zone, int daysBack = 0)
    {
        var local = TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(-daysBack);
        if (zone.IsInvalidTime(local)) local = local.AddHours(1);      // a zone that skips midnight: the day starts when the clock restarts
        var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }
}
