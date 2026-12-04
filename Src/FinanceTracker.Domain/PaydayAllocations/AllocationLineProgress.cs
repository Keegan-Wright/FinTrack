namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// How far a line of a payday's allocation has got.
/// </summary>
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
