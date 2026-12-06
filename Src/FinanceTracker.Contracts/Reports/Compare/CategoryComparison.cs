using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Compare;

/// <summary>
/// Spending by category in two months side by side, see
/// <see cref="Services.IReportService.GetCategoryComparisonAsync"/>.
/// </summary>
public class CategoryComparison
{
    /// <summary>
    /// Every month in the filters' dates, newest first, the months that can be compared.
    /// </summary>
    [Description("Every month in the filters' dates, newest first")]
    public IList<ReportPeriod> Months { get; init; } = [];

    /// <summary>
    /// The month looked at.
    /// </summary>
    [Description("The month looked at")]
    public required ReportPeriod Month { get; init; }

    /// <summary>
    /// The month it's compared with, null when the filters' dates only cover one month.
    /// </summary>
    [Description("The month it's compared with, empty when the dates only cover one month")]
    public ReportPeriod? Against { get; init; }

    /// <summary>
    /// All the spending in each, a category's spending counted once even with several categories.
    /// </summary>
    [Description("All the spending in the month and in the one compared with")]
    public required CategoryComparisonRow Total { get; init; }

    /// <summary>
    /// Each category spent on in either month, biggest change first.
    /// </summary>
    [Description("Each category spent on in either month, biggest change first")]
    public IList<CategoryComparisonRow> Categories { get; init; } = [];
}
