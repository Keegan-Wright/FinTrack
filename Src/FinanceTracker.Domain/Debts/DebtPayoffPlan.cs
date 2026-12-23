namespace FinanceTracker.Domain.Debts;

/// <summary>
/// When a set of debts is paid off, all together and each one.
/// </summary>
/// <param name="DebtFreeOn">When the last one's paid off, null when one never is.</param>
/// <param name="Months">How many months until then, null when one's never paid off.</param>
/// <param name="Interest">The interest paid on all of them until then, null when one's never paid off.</param>
/// <param name="Debts">Each debt, in the order the plan pays them off.</param>
public sealed record DebtPayoffPlan(DateOnly? DebtFreeOn, int? Months, decimal? Interest,
    IReadOnlyList<PlannedDebt> Debts)
{
    /// <summary>
    /// Whether one of the debts is never paid off.
    /// </summary>
    public bool IsNeverDebtFree => DebtFreeOn is null;
}
