namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// What someone pays into the shared account this payday.
/// </summary>
/// <param name="Earner">Who, and what they're paid.</param>
/// <param name="PaysIn">What they pay in, no more than they're paid.</param>
public sealed record PotShare(PotEarner Earner, decimal PaysIn);
