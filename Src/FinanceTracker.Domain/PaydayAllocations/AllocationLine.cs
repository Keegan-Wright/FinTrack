namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One line of a <see cref="PaydayAllocation"/>, what it's for, how much and where the money goes. Lines are filled
/// in order, the first first.
/// </summary>
/// <param name="Id">What identifies it, kept from one payday to the next. Empty for a new line, which
/// <see cref="PaydayAllocation.ReplaceLines"/> gives one.</param>
/// <param name="Kind">What it's for.</param>
/// <param name="TargetId">The budget, savings goal or debt it's for, or for <see cref="AllocationLineKind.Elsewhere"/>
/// the asset its money goes into, if any. Null for other kinds.</param>
/// <param name="Name">What the user calls it, needed for <see cref="AllocationLineKind.Elsewhere"/>, otherwise
/// null.</param>
/// <param name="Destination">Where its money goes.</param>
/// <param name="DestinationAccountId">The account for <see cref="AllocationDestination.Account"/>, otherwise
/// null.</param>
/// <param name="Amount">How its amount is set.</param>
/// <param name="Value">The amount for <see cref="AllocationAmount.Fixed"/>, or the percentage for
/// <see cref="AllocationAmount.Percent"/>, otherwise null.</param>
/// <param name="FullLimit">For a budget, whether to ask for its whole limit rather than less what rollover carries
/// in.</param>
public sealed record AllocationLine(
    Guid Id,
    AllocationLineKind Kind,
    Guid? TargetId,
    string? Name,
    AllocationDestination Destination,
    Guid? DestinationAccountId,
    AllocationAmount Amount,
    decimal? Value,
    bool FullLimit);
