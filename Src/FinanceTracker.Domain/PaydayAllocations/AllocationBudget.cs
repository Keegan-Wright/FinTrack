namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// A budget as an allocation needs it, its month as it stands.
/// </summary>
/// <param name="Id">The budget.</param>
/// <param name="Name">Its name.</param>
/// <param name="Limit">This month's limit.</param>
/// <param name="CarriedIn">What rollover carried into this month, negative when overspending was.</param>
public sealed record AllocationBudget(Guid Id, string Name, decimal Limit, decimal CarriedIn);
