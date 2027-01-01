namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// Someone who pays into the shared account and what they're paid this payday.
/// </summary>
/// <param name="Payer">How they pay in.</param>
/// <param name="Name">Their name.</param>
/// <param name="Income">What they're paid, 0 or more.</param>
/// <param name="IsExpected">Whether that's expected rather than seen arriving.</param>
public sealed record PotEarner(AllocationPayer Payer, string Name, decimal Income, bool IsExpected);
