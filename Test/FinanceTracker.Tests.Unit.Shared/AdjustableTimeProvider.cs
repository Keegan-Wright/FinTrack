namespace FinanceTracker.Tests.Unit.Shared;

/// <summary>
/// A clock that starts at <paramref name="utcNow"/> and only moves when the test moves it.
/// </summary>
public sealed class AdjustableTimeProvider(DateTime utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => _utcNow;

    /// <summary>
    /// Moves the clock on by <paramref name="time"/>.
    /// </summary>
    public void Advance(TimeSpan time) => _utcNow += time;
}
