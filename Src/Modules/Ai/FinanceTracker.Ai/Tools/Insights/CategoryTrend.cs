namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A category's latest month against its average over the months before.
/// </summary>
/// <param name="Category">The category.</param>
/// <param name="Spent">What was spent in the latest month.</param>
/// <param name="Average">The average over the months before, null when there's none.</param>
/// <param name="Change">The latest month less the average, positive when more was spent.</param>
/// <param name="ChangePercent">The change as a percentage of the average, null when nothing was spent before.</param>
public sealed record CategoryTrend(string Category, decimal Spent, decimal? Average, decimal Change,
    int? ChangePercent);
