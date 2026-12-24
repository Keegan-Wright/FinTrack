namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// One debt in a payoff plan.
/// </summary>
/// <param name="Name">The debt.</param>
/// <param name="PaidOffOn">When the plan pays it off, null when it never does.</param>
/// <param name="ThisMonth">What the plan pays towards it this month.</param>
public sealed record DebtPlanStep(string Name, DateOnly? PaidOffOn, decimal ThisMonth);
