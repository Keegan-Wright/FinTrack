namespace FinanceTracker.Tests.Unit.Client;

/// <summary>
/// A clock stopped at <paramref name="utcNow"/>, for pages that work out the current month, where the user is in
/// <paramref name="localTimeZone"/>, the machine's when omitted.
/// </summary>
public sealed class FixedTimeProvider(DateTime utcNow, TimeZoneInfo? localTimeZone = null) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));

    public override TimeZoneInfo LocalTimeZone => localTimeZone ?? base.LocalTimeZone;
}
