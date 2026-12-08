namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// What was spent on a category in two months.
/// </summary>
/// <param name="Category">The category, or all spending.</param>
/// <param name="Spent">What was spent in the month looked at.</param>
/// <param name="AgainstSpent">What was spent in the month it's set against.</param>
/// <param name="Change">The month looked at less the other, positive when more was spent.</param>
/// <param name="ChangePercent">The change as a percentage of the other month, null when nothing was spent then.</param>
public sealed record CategoryMonths(string Category, decimal Spent, decimal AgainstSpent, decimal Change,
    int? ChangePercent);
