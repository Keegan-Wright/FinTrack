namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// The views on the reports page, each with its own address.
/// </summary>
public enum ReportTab
{
    /// <summary>
    /// Everything together, drilled into from all time down to a day.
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
    /// Each category's last month against its average.
    /// </summary>
    Trends,

    /// <summary>
    /// Spending by category in two months side by side.
    /// </summary>
    Compare,

    /// <summary>
    /// Needs, wants and savings against the user's split.
    /// </summary>
    NeedsAndWants,

    /// <summary>
    /// Where the user spends, place by place.
    /// </summary>
    Places,

    /// <summary>
    /// Each day shaded by what was spent.
    /// </summary>
    Calendar,

    /// <summary>
    /// What the user pays against a year earlier.
    /// </summary>
    Inflation
}
