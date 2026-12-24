namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// A debt as an allocation needs it.
/// </summary>
/// <param name="Id">The debt.</param>
/// <param name="Name">Its name.</param>
/// <param name="MonthlyPayment">What the user pays each month, as their payoff plan has it.</param>
/// <param name="Owed">What's still owed, so no more than that is asked.</param>
public sealed record AllocationDebt(Guid Id, string Name, decimal MonthlyPayment, decimal Owed);
