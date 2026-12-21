using System.ComponentModel;
using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// A bill only paid in one of the periods, so it has no price to compare.
/// </summary>
public class InflationOtherBill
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
    /// Its last payment, above 0.
    /// </summary>
    [Description("Its last payment")]
    public required decimal Amount { get; init; }
}
