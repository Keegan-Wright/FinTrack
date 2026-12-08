using System.ComponentModel;
using FinanceTracker.Contracts.Reports;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// Where the user spends, each place with its visits and total over the months in the filters' dates, see
/// <see cref="Services.IReportService.GetPlacesAsync"/>.
/// </summary>
public class PlacesReport
{
    /// <summary>
    /// The months in the dates, oldest first. Each place's <see cref="PlaceSummary.Monthly"/> lines up with them.
    /// </summary>
    [Description("The months in the dates, oldest first")]
    public IList<ReportPeriod> Months { get; init; } = [];

    /// <summary>
    /// Each place spent at, the most spent first.
    /// </summary>
    [Description("Each place spent at, the most spent first")]
    public IList<PlaceSummary> Places { get; init; } = [];
}
