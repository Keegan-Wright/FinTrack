using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// A place visited often enough in both periods, with the average a visit in each.
/// </summary>
public class InflationPlace : InflationFigure
{
    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("The place's name, as the user calls it")]
    public required string Name { get; init; }

    /// <summary>
    /// How many visits were made in the dates looked at.
    /// </summary>
    [Description("How many visits were made in the dates looked at")]
    public required int Visits { get; init; }

    /// <summary>
    /// How many visits were made a year earlier.
    /// </summary>
    [Description("How many visits were made a year earlier")]
    public required int VisitsBefore { get; init; }
}
