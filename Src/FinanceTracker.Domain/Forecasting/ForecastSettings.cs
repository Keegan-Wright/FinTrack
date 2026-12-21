using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// The user's settings for their cash flow forecast, and whether it was last below nothing, so they're told once each
/// time it goes below. One per user, made when first needed.
/// </summary>
public sealed class ForecastSettings : AggregateRoot
{
    [Obsolete("EF Use Only")]
    private ForecastSettings()
    {
    }

    /// <param name="userId">The user they belong to.</param>
    public ForecastSettings(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// What the user wants to keep at least, taken off before safe to spend. 0 for nothing.
    /// </summary>
    public decimal KeepAtLeast { get; private set; }

    /// <summary>
    /// When the forecast was first seen going below nothing before payday, null while it isn't.
    /// </summary>
    public DateTime? BelowZeroSince { get; private set; }

    /// <summary>
    /// Changes what the user wants to keep at least.
    /// </summary>
    /// <param name="amount">The amount, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">It's below nothing.</exception>
    public void ChangeKeepAtLeast(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        KeepAtLeast = amount;
    }

    /// <summary>
    /// Records whether the forecast goes below nothing before payday.
    /// </summary>
    /// <param name="goesBelowZero">Whether it does now.</param>
    /// <param name="now">The time now.</param>
    /// <returns>Whether it's only just gone below, so the user should be told.</returns>
    public bool RecordForecast(bool goesBelowZero, DateTime now)
    {
        if (!goesBelowZero)
        {
            BelowZeroSince = null;

            return false;
        }

        if (BelowZeroSince is not null)
        {
            return false;
        }

        BelowZeroSince = now;

        return true;
    }
}
