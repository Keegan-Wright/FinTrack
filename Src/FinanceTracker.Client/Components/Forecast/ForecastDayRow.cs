namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// A day on the Forecast page's list, see <see cref="ForecastViews.Rows"/>.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Balance">The balance at the end of the day, in the view.</param>
/// <param name="Lines">Its money in and out, budgets left out.</param>
public sealed record ForecastDayRow(DateOnly Date, decimal Balance, IReadOnlyList<ForecastLine> Lines);
