namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// A month on a health tile's chart.
/// </summary>
/// <param name="Label">The month's short name.</param>
/// <param name="Value">The figure that month, null when there was nothing to work it out from.</param>
public sealed record HealthPoint(string Label, decimal? Value);
