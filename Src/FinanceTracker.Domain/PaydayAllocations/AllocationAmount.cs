namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// How an <see cref="AllocationLine"/>'s amount is set.
/// </summary>
public enum AllocationAmount
{
    /// <summary>
    /// What the budget, goal, debt or bills it's for asks.
    /// </summary>
    Suggested = 1,

    /// <summary>
    /// A set amount.
    /// </summary>
    Fixed = 2,

    /// <summary>
    /// A percentage of what's suggested, a share of a household budget for one, or of the whole amount for a line
    /// that goes elsewhere.
    /// </summary>
    Percent = 3
}
