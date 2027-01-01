namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Which step of sharing out the household's pay a transfer is.
/// </summary>
public enum AllocationTransferKind
{
    /// <summary>
    /// Someone paying into the shared account.
    /// </summary>
    PayIn = 1,

    /// <summary>
    /// From the account the lines are paid from to another account, for every line that goes there.
    /// </summary>
    ToAccount = 2,

    /// <summary>
    /// From the account the lines are paid from to somewhere FinTrack doesn't see, for one line.
    /// </summary>
    OffFinTrack = 3,

    /// <summary>
    /// From the shared account to the one the rest moves on to, all but what its own bills need.
    /// </summary>
    MoveOn = 4
}
