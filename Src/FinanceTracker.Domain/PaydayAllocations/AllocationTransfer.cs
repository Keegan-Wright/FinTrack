namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One transfer to make when the household's pay is shared out.
/// </summary>
/// <param name="Id">What identifies it from one time it's worked out to the next. The person paying in, the account
/// it goes to, or the line for one going off FinTrack.</param>
/// <param name="Kind">Which step it is.</param>
/// <param name="FromAccountId">The account it leaves, null when FinTrack doesn't see it.</param>
/// <param name="ToAccountId">The account it goes to, null when FinTrack doesn't see it.</param>
/// <param name="Amount">How much, more than 0.</param>
/// <param name="Parts">What it's for, empty for someone paying in or the rest moving on.</param>
public sealed record AllocationTransfer(
    Guid Id,
    AllocationTransferKind Kind,
    Guid? FromAccountId,
    Guid? ToAccountId,
    decimal Amount,
    IReadOnlyList<AllocationTransferPart> Parts);
