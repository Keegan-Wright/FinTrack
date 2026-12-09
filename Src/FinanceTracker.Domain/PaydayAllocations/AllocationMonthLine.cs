namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One line of a payday's allocation as it stood that payday, and how far it's got.
/// </summary>
/// <param name="LineId">The allocation's line.</param>
/// <param name="Kind">What it's for.</param>
/// <param name="Name">Its budget's, goal's or debt's name, or its own, null for bills and what's left.</param>
/// <param name="Destination">Where its money goes.</param>
/// <param name="DestinationAccountId">The account its money goes to, for <see cref="AllocationDestination.Account"/>.
/// </param>
/// <param name="Given">What it gets this payday.</param>
/// <param name="AmountThisMonth">An amount the user set for this payday alone, null to use the line's own.</param>
/// <param name="Progress">How far it's got.</param>
/// <param name="TransactionId">The transaction seen moving its money, for <see cref="AllocationLineProgress.Seen"/>.
/// </param>
/// <param name="DoneOn">The day it was seen or ticked off.</param>
/// <param name="KeptOpen">Whether the user unticked it, so it's no longer ticked off by what's seen.</param>
/// <param name="AssetId">The asset its money goes into, for an <see cref="AllocationLineKind.Elsewhere"/> line tied
/// to one, otherwise null.</param>
public sealed record AllocationMonthLine(
    Guid LineId,
    AllocationLineKind Kind,
    string? Name,
    AllocationDestination Destination,
    Guid? DestinationAccountId,
    decimal Given,
    decimal? AmountThisMonth,
    AllocationLineProgress Progress,
    Guid? TransactionId,
    DateOnly? DoneOn,
    bool KeptOpen,
    Guid? AssetId = null)
{
    /// <summary>
    /// Whether there's nothing left to do for it.
    /// </summary>
    public bool IsDone => Progress != AllocationLineProgress.Waiting;

    /// <summary>
    /// Whether its money was moved, seen leaving the account or ticked off by hand.
    /// </summary>
    public bool WasMoved => Progress is AllocationLineProgress.Seen or AllocationLineProgress.ByHand;
}
