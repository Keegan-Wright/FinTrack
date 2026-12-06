namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// A month on the trends chart.
/// </summary>
/// <param name="Label">The month's short name.</param>
/// <param name="Spent">What was spent in it.</param>
/// <param name="Average">The average of the months before it, null for the first month.</param>
public sealed record TrendPoint(string Label, decimal Spent, decimal? Average);
