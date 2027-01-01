namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Someone paying into the shared account, as it stood that payday.
/// </summary>
/// <param name="MemberId">The household member.</param>
/// <param name="Name">Their name.</param>
/// <param name="Income">What they were paid.</param>
/// <param name="IsExpected">Whether that was still expected rather than seen arriving.</param>
/// <param name="PaysIn">What they pay in.</param>
public sealed record AllocationMonthPerson(
    Guid MemberId,
    string Name,
    decimal Income,
    bool IsExpected,
    decimal PaysIn);
