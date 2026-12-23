namespace FinanceTracker.Domain.Debts;

/// <summary>
/// A debt as a payoff plan sees it.
/// </summary>
/// <param name="Id">The debt.</param>
/// <param name="Owed">What's owed today.</param>
/// <param name="InterestRate">The yearly interest rate, as a percentage.</param>
/// <param name="MonthlyPayment">What's paid towards it a month without the plan.</param>
public sealed record DebtToPlan(Guid Id, decimal Owed, decimal InterestRate, decimal MonthlyPayment);
