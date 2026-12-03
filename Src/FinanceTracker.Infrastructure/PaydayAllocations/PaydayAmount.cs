namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// What a payday allocation shares out this payday.
/// </summary>
/// <param name="Amount">How much, 0 or more.</param>
/// <param name="IsExpected">Whether it's what's expected rather than what was seen arriving.</param>
internal sealed record PaydayAmount(decimal Amount, bool IsExpected);
