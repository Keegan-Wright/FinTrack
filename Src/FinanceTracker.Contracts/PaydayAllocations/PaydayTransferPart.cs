using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// What some of a transfer is for.
/// </summary>
public class PaydayTransferPart
{
    /// <summary>
    /// What kind of line it's for.
    /// </summary>
    [Description("What kind of line it's for")]
    public AllocationLineKind Kind { get; init; }

    /// <summary>
    /// The line's name, null for bills, yearly costs and what's left.
    /// </summary>
    [Description("The line's name, null for bills, yearly costs and what's left")]
    public string? Name { get; init; }

    /// <summary>
    /// How much of the transfer is for it.
    /// </summary>
    [Description("How much of the transfer is for it")]
    public decimal Amount { get; init; }
}
