using System.ComponentModel;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// An amount for one line for this payday alone. Validate it with
/// <see cref="Validation.ChangePaydayLineAmountValidator"/>.
/// </summary>
public class ChangePaydayLineAmount
{
    /// <summary>
    /// The amount, or null to use the line's own again.
    /// </summary>
    [Description("The amount for this payday alone, null to use the line's own")]
    public decimal? Amount { get; set; }
}
