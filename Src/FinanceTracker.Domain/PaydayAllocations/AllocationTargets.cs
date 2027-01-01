namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// What an allocation's lines can be for, as they stand this payday. A line whose budget, goal or debt isn't here
/// is shown as missing, as it was deleted or is no longer shared.
/// </summary>
/// <param name="Budgets">The budgets the user can see, by id.</param>
/// <param name="Goals">The savings goals the user can see, by id.</param>
/// <param name="Debts">The debts the user can see, by id.</param>
/// <param name="BillsDue">What's still to pay of the bills due from the account before the next payday.</param>
/// <param name="YearlyCostsSetAside">What to put aside a month for the costs that come round less often than
/// monthly.</param>
public sealed record AllocationTargets(
    IReadOnlyDictionary<Guid, AllocationBudget> Budgets,
    IReadOnlyDictionary<Guid, AllocationGoal> Goals,
    IReadOnlyDictionary<Guid, AllocationDebt> Debts,
    decimal BillsDue,
    decimal YearlyCostsSetAside = 0)
{
    /// <summary>
    /// What <see cref="BillsDue"/> is by the account each bill is paid from, for the household's pay, whose shared
    /// account tops those accounts up. Empty otherwise.
    /// </summary>
    public IReadOnlyDictionary<Guid, decimal> BillsByAccount { get; init; } = new Dictionary<Guid, decimal>();

    /// <summary>
    /// Nothing to point at and no bills due.
    /// </summary>
    public static AllocationTargets None { get; } = new(
        new Dictionary<Guid, AllocationBudget>(), new Dictionary<Guid, AllocationGoal>(),
        new Dictionary<Guid, AllocationDebt>(), 0);
}
