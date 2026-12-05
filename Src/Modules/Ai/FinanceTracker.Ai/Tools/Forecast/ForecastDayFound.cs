namespace FinanceTracker.Ai.Tools.Forecast;

/// <summary>
/// A forecast day with money coming in or going out other than budget spending.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Balance">Every account together at the end of the day.</param>
/// <param name="SpendableBalance">Every account but savings together at the end of the day.</param>
/// <param name="Money">What comes in and goes out, budget spending aside.</param>
public sealed record ForecastDayFound(DateOnly Date, decimal Balance, decimal SpendableBalance,
    List<ForecastMoneyFound> Money)
{
    /// <summary>
    /// The budgets' spending forecast for the day, null when there's none.
    /// </summary>
    public decimal? BudgetSpending { get; init; }
}
