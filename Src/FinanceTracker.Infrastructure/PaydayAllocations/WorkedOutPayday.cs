using FinanceTracker.Domain.PaydayAllocations;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// An allocation worked out for the current payday, see <see cref="PaydayAllocationWorkings"/>.
/// </summary>
/// <param name="Period">The current pay period.</param>
/// <param name="Amount">What's shared out.</param>
/// <param name="Targets">The budgets, goals, debts and bills the lines are for.</param>
/// <param name="MoneyOut">What left the account during the period.</param>
/// <param name="Result">The lines worked out.</param>
/// <param name="Month">The payday's record, null for a suggestion.</param>
/// <param name="Household">The household's pay shared out, null for any other basis.</param>
internal sealed record WorkedOutPayday(
    PayPeriod Period,
    PaydayAmount Amount,
    AllocationTargets Targets,
    IReadOnlyList<AllocationMoneyOut> MoneyOut,
    AllocationResult Result,
    PaydayAllocationMonth? Month,
    WorkedOutHousehold? Household = null);
