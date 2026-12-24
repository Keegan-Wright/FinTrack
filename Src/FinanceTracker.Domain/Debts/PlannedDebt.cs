namespace FinanceTracker.Domain.Debts;

/// <summary>
/// One debt in a payoff plan, and when the plan clears it.
/// </summary>
/// <param name="Id">The debt.</param>
/// <param name="Forecast">When it's paid off and the interest paid until then.</param>
public sealed record PlannedDebt(Guid Id, DebtForecast Forecast)
{
    /// <summary>
    /// What the plan pays towards it in its first month, its own payment and any extra, never more than what's owed.
    /// </summary>
    public decimal FirstMonth { get; init; }
}
