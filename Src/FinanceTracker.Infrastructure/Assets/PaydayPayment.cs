using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// A payday allocation line whose money went into an asset, and whose allocation it is.
/// </summary>
/// <param name="UserId">Whose payday it was.</param>
/// <param name="Line">The line as it stood that payday.</param>
internal sealed record PaydayPayment(Guid UserId, AllocationMonthLine Line);
