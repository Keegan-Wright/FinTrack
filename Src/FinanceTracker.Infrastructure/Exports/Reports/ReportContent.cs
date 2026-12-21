using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// Everything on a report PDF, gathered by <see cref="ReportDocumentBuilder"/> and laid out by
/// <see cref="ReportDocument"/>.
/// </summary>
public sealed record ReportContent
{
    /// <summary>
    /// Which report it is.
    /// </summary>
    public required ReportBreakdown Breakdown { get; init; }

    /// <summary>
    /// Over time, by account or by tag, what it's about, most money out first. All accounts together over time, or
    /// each account or tag. Empty for the other reports.
    /// </summary>
    public IReadOnlyList<ReportRow> Subjects { get; init; } = [];

    /// <summary>
    /// The trends, for <see cref="ReportBreakdown.Trends"/>.
    /// </summary>
    public CategoryTrendsReport? Trends { get; init; }

    /// <summary>
    /// The two months side by side, for <see cref="ReportBreakdown.Compare"/>.
    /// </summary>
    public CategoryComparison? Comparison { get; init; }

    /// <summary>
    /// Needs, wants and savings, for <see cref="ReportBreakdown.NeedsAndWants"/>.
    /// </summary>
    public TagGroupReport? Groups { get; init; }

    /// <summary>
    /// Where the money was spent, for <see cref="ReportBreakdown.Places"/>.
    /// </summary>
    public PlacesReport? Places { get; init; }

    /// <summary>
    /// Spending by day, for <see cref="ReportBreakdown.Calendar"/>.
    /// </summary>
    public SpendingCalendar? Calendar { get; init; }

    /// <summary>
    /// What the user pays against a year earlier, for <see cref="ReportBreakdown.Inflation"/>.
    /// </summary>
    public InflationReport? Inflation { get; init; }

    /// <summary>
    /// The first day it covers, null from the start.
    /// </summary>
    public DateOnly? From { get; init; }

    /// <summary>
    /// The last day it covers, null up to today.
    /// </summary>
    public DateOnly? To { get; init; }

    /// <summary>
    /// The other filters chosen, by name, e.g. Accounts: Main, Savings. Empty for everything.
    /// </summary>
    public required IReadOnlyList<string> Filters { get; init; }

    /// <summary>
    /// The day it was made, where the user is.
    /// </summary>
    public required DateOnly MadeOn { get; init; }
}
