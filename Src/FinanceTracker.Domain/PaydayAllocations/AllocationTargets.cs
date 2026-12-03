namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// What an allocation's lines can be for, as they stand this payday. A line whose budget, goal or debt isn't here
/// is shown as missing, as it was deleted or is no longer shared.
/// </summary>
/// <param name="Budgets">The budgets the user can see, by id.</param>
/// <param name="Goals">The savings goals the user can see, by id.</param>
/// <param name="Debts">The debts the user can see, by id.</param>
/// <param name="BillsDue">What's still to pay of the bills due from the account before the next payday.</param>
public sealed record AllocationTargets(
    IReadOnlyDictionary<Guid, AllocationBudget> Budgets,
    IReadOnlyDictionary<Guid, AllocationGoal> Goals,
    IReadOnlyDictionary<Guid, AllocationDebt> Debts,
    decimal BillsDue)
{
    /// <summary>
    /// Nothing to point at and no bills due.
    /// </summary>
    public static AllocationTargets None { get; } = new(
        new Dictionary<Guid, AllocationBudget>(), new Dictionary<Guid, AllocationGoal>(),
        new Dictionary<Guid, AllocationDebt>(), 0);
}
