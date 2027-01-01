namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// How much of a transfer is for one line.
/// </summary>
/// <param name="LineId">The line.</param>
/// <param name="Amount">How much.</param>
public sealed record AllocationTransferPart(Guid LineId, decimal Amount);
