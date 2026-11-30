namespace FinanceTracker.Tests.Unit.Shared;

/// <summary>
/// A clock stopped at <paramref name="utcNow"/>, where the user is in <paramref name="localTimeZone"/>, UTC when
/// omitted. Never the machine's, so a test gives the same answer wherever it runs.
/// </summary>
public sealed class FixedTimeProvider(DateTime utcNow, TimeZoneInfo? localTimeZone = null) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));

    public override TimeZoneInfo LocalTimeZone => localTimeZone ?? TimeZoneInfo.Utc;
}
