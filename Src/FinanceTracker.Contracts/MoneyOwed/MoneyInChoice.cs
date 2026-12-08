using System.ComponentModel;

namespace FinanceTracker.Contracts.MoneyOwed;

/// <summary>
/// Money in the user could say brought back what they expected.
/// </summary>
public class MoneyInChoice
{
    /// <summary>
    /// The money in.
    /// </summary>
    [Description("The money in")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// What the bank called it.
    /// </summary>
    [Description("What the bank called it")]
    public required string Description { get; init; }

    /// <summary>
    /// How much came in, more than 0.
    /// </summary>
    [Description("How much came in, more than 0")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The day it came in.
    /// </summary>
    [Description("The day it came in")]
    public DateOnly On { get; init; }
}
