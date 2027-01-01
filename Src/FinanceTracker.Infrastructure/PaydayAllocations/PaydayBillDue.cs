namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// A bill due during a pay period, one for each time it's due.
/// </summary>
/// <param name="AccountId">The account it's paid from, the shown copy of a joint account.</param>
/// <param name="Name">What it's called.</param>
/// <param name="Due">The day it's due.</param>
/// <param name="Amount">What it's expected to cost, or what was paid when that's more.</param>
internal sealed record PaydayBillDue(Guid AccountId, string Name, DateOnly Due, decimal Amount);
