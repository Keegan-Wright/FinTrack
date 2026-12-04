using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.PaydayAllocations;

/// <summary>
/// How far a line of this payday's allocation has got.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AllocationLineProgress>))]
public enum AllocationLineProgress
{
    /// <summary>
    /// Its money is still to move.
    /// </summary>
    Waiting = 1,

    /// <summary>
    /// Its money stays in the account it arrived in, or it gets nothing, so there's nothing to do.
    /// </summary>
    NothingToMove = 2,

    /// <summary>
    /// A transfer or payment of its amount was seen leaving the account.
    /// </summary>
    Seen = 3,

    /// <summary>
    /// The user ticked it off.
    /// </summary>
    ByHand = 4
}
