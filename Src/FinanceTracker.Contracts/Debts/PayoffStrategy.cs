namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// Which debt a payoff plan pays extra towards first.
/// </summary>
public enum PayoffStrategy
{
    /// <summary>
    /// The highest interest rate first, which pays the least interest.
    /// </summary>
    Avalanche = 1,

    /// <summary>
    /// The smallest balance first, which clears a debt soonest.
    /// </summary>
    Snowball = 2
}
