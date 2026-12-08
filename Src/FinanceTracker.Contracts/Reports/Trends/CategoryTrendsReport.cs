using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Trends;

/// <summary>
/// Each category's spending over 12 months against its average, see
/// <see cref="Services.IReportService.GetCategoryTrendsAsync"/>.
/// </summary>
public class CategoryTrendsReport
{
    /// <summary>
    /// Every month in the filters' dates, oldest first. The last is the one each category is compared in.
    /// </summary>
    [Description("Every month in the filters' dates, oldest first")]
    public IList<ReportPeriod> Months { get; init; } = [];

    /// <summary>
    /// How many months before each month its average is over, at most.
    /// </summary>
    [Description("How many months before each month its average is over, at most")]
    public required int AverageMonths { get; init; }

    /// <summary>
    /// Each category spent on in those months, furthest from its average in the last month first. None with fewer
    /// than two months, as there's nothing to compare with.
    /// </summary>
    [Description("Each category, furthest from its average in the last month first")]
    public IList<CategoryTrendLine> Categories { get; init; } = [];
}
