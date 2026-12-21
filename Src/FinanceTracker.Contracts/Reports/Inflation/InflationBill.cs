using System.ComponentModel;
using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// A bill paid in both periods, with what each payment cost in them.
/// </summary>
public class InflationBill : InflationFigure
{
    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("The bill's name")]
    public required string Name { get; init; }

    /// <summary>
    /// How often it's paid.
    /// </summary>
    [Description("How often it's paid")]
    public required BillFrequency Frequency { get; init; }

    /// <summary>
    /// Whether its amount varies with use, e.g. energy, so its figures are average payments rather than prices.
    /// </summary>
    [Description("Whether its amount varies with use, so the figures are average payments rather than prices")]
    public bool VariesWithUse { get; init; }
}
