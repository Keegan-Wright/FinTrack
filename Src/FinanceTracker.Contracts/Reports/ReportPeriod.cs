using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports;

/// <summary>
/// A month of a report, the user's pay period named after it, or the calendar month until their pay is picked up.
/// </summary>
public class ReportPeriod
{
    /// <summary>
    /// The year it's named in.
    /// </summary>
    [Description("The year the month is named in")]
    public required int Year { get; init; }

    /// <summary>
    /// The month it's named after, 1 to 12.
    /// </summary>
    [Description("The month, 1 to 12")]
    public required int MonthNumber { get; init; }

    /// <summary>
    /// Its first day.
    /// </summary>
    [Description("Its first day")]
    public required DateOnly Start { get; init; }

    /// <summary>
    /// Its last day.
    /// </summary>
    [Description("Its last day")]
    public required DateOnly End { get; init; }
}
