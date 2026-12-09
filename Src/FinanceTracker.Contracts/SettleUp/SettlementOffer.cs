using System.ComponentModel;

namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// A payment between the user and someone that may settle up some of what's owed.
/// </summary>
public class SettlementOffer
{
    /// <summary>
    /// The payment.
    /// </summary>
    [Description("The payment")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// How much, more than 0.
    /// </summary>
    [Description("How much, more than 0")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The day it was paid.
    /// </summary>
    [Description("The day it was paid")]
    public DateOnly On { get; init; }

    /// <summary>
    /// What the bank called it.
    /// </summary>
    [Description("What the bank called it")]
    public required string Description { get; init; }

    /// <summary>
    /// Which way it went.
    /// </summary>
    [Description("Which way it went")]
    public SettlementDirection Direction { get; init; }
}
