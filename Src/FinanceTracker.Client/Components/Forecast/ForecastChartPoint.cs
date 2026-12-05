namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// A day on <see cref="ForecastChart"/>.
/// </summary>
/// <param name="Label">The day as the axis shows it, e.g. <c>25 Dec</c>.</param>
/// <param name="Balance">The balance at the end of the day.</param>
public sealed record ForecastChartPoint(string Label, decimal Balance);
