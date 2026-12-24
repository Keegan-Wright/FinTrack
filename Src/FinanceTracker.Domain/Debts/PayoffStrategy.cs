namespace FinanceTracker.Domain.Debts;

/// <summary>
/// Which debt a payoff plan pays extra towards first.
/// </summary>
public enum PayoffStrategy
{
    /// <summary>
    /// The highest interest rate first, which pays the least interest.
    /// </summary>
    Avalanche,

    /// <summary>
    /// The smallest balance first, which clears a debt soonest.
    /// </summary>
    Snowball
}
