using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// What an allocation line sets money aside for.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AllocationLineKind>))]
public enum AllocationLineKind
{
    /// <summary>
    /// A budget, asking for its limit, less what rollover carries in unless the line asks for the full limit.
    /// </summary>
    Budget = 1,

    /// <summary>
    /// A savings goal, asking for its monthly contribution until it's reached.
    /// </summary>
    SavingsGoal = 2,

    /// <summary>
    /// A debt, asking for its monthly payment until it's paid off.
    /// </summary>
    Debt = 3,

    /// <summary>
    /// The bills due from the account before the next payday.
    /// </summary>
    Bills = 4,

    /// <summary>
    /// Somewhere FinTrack doesn't see, named by the user, e.g. a pension top-up.
    /// </summary>
    Elsewhere = 5,

    /// <summary>
    /// What's left once every other line has its share.
    /// </summary>
    Remainder = 6,

    /// <summary>
    /// What to put aside a month for the costs that come round less often than monthly, e.g. car insurance.
    /// </summary>
    YearlyCosts = 7
}
