using System.ComponentModel;

namespace FinanceTracker.Contracts.YearlyCosts;

/// <summary>
/// The user's costs that come round less often than monthly, and what to put aside for them all each month.
/// </summary>
public class YearlyCosts
{
    /// <summary>
    /// Each cost, soonest first.
    /// </summary>
    [Description("Each cost, soonest first")]
    public List<YearlyCost> Costs { get; init; } = [];

    /// <summary>
    /// What to put aside a month to have every cost by its date.
    /// </summary>
    [Description("What to put aside a month to have every cost by its date")]
    public decimal SetAsidePerMonth { get; init; }
}
