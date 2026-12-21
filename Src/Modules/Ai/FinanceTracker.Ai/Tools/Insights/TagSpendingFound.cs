namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A tag or bank category spent on in both periods, with all spent on it in each.
/// </summary>
/// <param name="Tag">The tag or bank category.</param>
/// <param name="Before">What was spent a year earlier.</param>
/// <param name="Now">What was spent in the dates looked at.</param>
/// <param name="ChangePercent">The change as a percentage of before.</param>
public sealed record TagSpendingFound(string Tag, decimal Before, decimal Now, decimal? ChangePercent);
