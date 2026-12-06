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
    /// Needs, wants and savings against the user's split.
    /// </summary>
    NeedsAndWants
}
