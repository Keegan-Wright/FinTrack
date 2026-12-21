namespace FinanceTracker.Contracts.Reports;

/// <summary>
/// Each report the reports page shows, from the server, and the PDF of it.
/// </summary>
public enum ReportBreakdown
{
    /// <summary>
    /// Everything together.
    /// </summary>
    OverTime,

    /// <summary>
    /// One report per account.
    /// </summary>
    ByAccount,

    /// <summary>
    /// One report per tag.
    /// </summary>
    ByTag,

    /// <summary>
    /// Each category's last month against its average over the months before.
    /// </summary>
    Trends,

    /// <summary>
    /// Spending by category in two months side by side.
    /// </summary>
    Compare,

    /// <summary>
    /// Needs, wants and savings as shares of money in, and each month's spending by group.
    /// </summary>
    NeedsAndWants,

    /// <summary>
    /// Each place spent at, the most spent first.
    /// </summary>
    Places,

    /// <summary>
    /// Spending by day as a calendar, darker for more.
    /// </summary>
    Calendar,

    /// <summary>
    /// What the user pays against a year earlier.
    /// </summary>
    Inflation
}
