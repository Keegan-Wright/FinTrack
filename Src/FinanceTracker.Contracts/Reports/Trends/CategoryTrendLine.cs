using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Trends;

/// <summary>
/// A category's spending each month, and its average over the months before each. Amounts spent are positive.
/// </summary>
public class CategoryTrendLine
{
    /// <summary>
    /// The tag or bank category.
    /// </summary>
    [Description("The tag or bank category")]
    public required string Category { get; init; }

    /// <summary>
    /// What was spent in each month, in the order of <see cref="CategoryTrendsReport.Months"/>.
    /// </summary>
    [Description("Spent in each month, oldest first")]
    public IList<decimal> Spent { get; init; } = [];

    /// <summary>
    /// The average spent in the months before each month, in the same order. Null for the first month, which has
    /// none before it in the filters' dates.
    /// </summary>
    [Description("The average of the months before each month, oldest first, empty for the first")]
    public IList<decimal?> Average { get; init; } = [];

    /// <summary>
    /// How much more was spent in the last month than its average, less than 0 for less.
    /// </summary>
    [Description("Spent in the last month less its average")]
    public required decimal Change { get; init; }

    /// <summary>
    /// The change as a whole percentage of the average, null when nothing was spent on it before.
    /// </summary>
    [Description("The change as a percentage of the average, empty when nothing was spent before")]
    public int? ChangePercent { get; init; }
}
