namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The day a time falls on where the install is.
/// </summary>
internal static class LocalDay
{
    /// <summary>
    /// The day.
    /// </summary>
    /// <param name="timeProvider">The clock, whose time zone the day is in.</param>
    /// <param name="utc">The time, in UTC.</param>
    public static DateOnly Of(TimeProvider timeProvider, DateTime utc)
    {
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            timeProvider.LocalTimeZone);

        return DateOnly.FromDateTime(local);
    }

    /// <summary>
    /// The day, null when there's no time.
    /// </summary>
    /// <param name="timeProvider">The clock, whose time zone the day is in.</param>
    /// <param name="utc">The time, in UTC.</param>
    public static DateOnly? OrNull(TimeProvider timeProvider, DateTime? utc)
    {
        if (utc is not { } time)
        {
            return null;
        }

        return Of(timeProvider, time);
    }
}
