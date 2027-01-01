using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// A bill due this pay period, one for each time it's due.
/// </summary>
public class PaydayBill
{
    /// <summary>
    /// What the bill is called.
    /// </summary>
    [Description("What the bill is called")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// The day it's due.
    /// </summary>
    [Description("The day it's due")]
    public DateOnly Due { get; init; }

    /// <summary>
    /// What it's expected to cost, or what was paid when that's more.
    /// </summary>
    [Description("What it's expected to cost, or what was paid when that's more")]
    public decimal Amount { get; init; }
}
