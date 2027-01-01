namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One transfer of a payday's household pay as it stood that payday, and how far it's got.
/// </summary>
/// <param name="Id">See <see cref="AllocationTransfer.Id"/>.</param>
/// <param name="Kind">Which step it is.</param>
/// <param name="FromAccountId">The account it leaves, null when FinTrack doesn't see it.</param>
/// <param name="ToAccountId">The account it goes to, null when FinTrack doesn't see it.</param>
/// <param name="Amount">How much to move.</param>
/// <param name="Moved">How much of it was seen moving.</param>
/// <param name="Progress">How far it's got.</param>
/// <param name="TransactionId">The transaction that finished it, for <see cref="AllocationLineProgress.Seen"/>.
/// </param>
/// <param name="DoneOn">The day it was all seen or ticked off.</param>
/// <param name="KeptOpen">Whether the user unticked it, so it's no longer ticked off by what's seen.</param>
public sealed record AllocationMonthTransfer(
    Guid Id,
    AllocationTransferKind Kind,
    Guid? FromAccountId,
    Guid? ToAccountId,
    decimal Amount,
    decimal Moved,
    AllocationLineProgress Progress,
    Guid? TransactionId,
    DateOnly? DoneOn,
    bool KeptOpen)
{
    /// <summary>
    /// Whether there's nothing left to do for it.
    /// </summary>
    public bool IsDone => Progress != AllocationLineProgress.Waiting;
}
