using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// Whether a transaction is savings interest earned, for when the bank's category misses it or gets it wrong.
/// </summary>
public class ChangeTransactionInterest
{
    /// <summary>
    /// Whether it's interest earned.
    /// </summary>
    [Description("Whether it's interest earned")]
    public required bool IsInterest { get; init; }
}
