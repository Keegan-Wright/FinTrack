namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// One of the inflation headlines, what it cost a year earlier against now.
/// </summary>
/// <param name="Before">What it cost a year earlier.</param>
/// <param name="Now">What it costs in the dates looked at.</param>
/// <param name="Change">How much more it costs, less than 0 for less.</param>
/// <param name="ChangePercent">The change as a percentage of before, null when it cost nothing then.</param>
public sealed record PriceChange(decimal Before, decimal Now, decimal Change, decimal? ChangePercent);
