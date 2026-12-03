using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// How an allocation line's amount is set.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AllocationAmount>))]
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
    /// A percentage of what's suggested, or of the whole amount for a line going elsewhere.
    /// </summary>
    Percent = 3
}
