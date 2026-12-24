namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// When one way of paying makes the user debt free.
/// </summary>
/// <param name="DebtFreeOn">When the last debt is paid off, null when one never is.</param>
/// <param name="Months">How many months until then, null when one never is.</param>
/// <param name="Interest">The interest paid until then, null when one never is.</param>
public sealed record DebtPlanWay(DateOnly? DebtFreeOn, int? Months, decimal? Interest);
