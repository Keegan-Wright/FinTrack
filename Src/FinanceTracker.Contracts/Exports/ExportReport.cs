using System.ComponentModel;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Exports;

/// <summary>
/// Which report to make a PDF of, as the reports page shows it.
/// </summary>
public class ExportReport
{
    /// <summary>
    /// Which report.
    /// </summary>
    [Description("Which report")]
    public ReportBreakdown Breakdown { get; init; }

    /// <summary>
    /// The transactions it covers, as the reports page filters them.
    /// </summary>
    [Description("The transactions it covers")]
    public FilterTransactions Filters { get; init; } = new();

    /// <summary>
    /// For trends, how many months before the last the average is over, as the page has it.
    /// </summary>
    [Description("For trends, how many months the average is over")]
    public int AverageMonths { get; init; } = 3;

    /// <summary>
    /// For compare, any day of the month looked at, null for the latest.
    /// </summary>
    [Description("For compare, the month looked at")]
    public DateOnly? Month { get; init; }

    /// <summary>
    /// For compare, any day of the month it's set against, null for the one before.
    /// </summary>
    [Description("For compare, the month it's set against")]
    public DateOnly? AgainstMonth { get; init; }
}
