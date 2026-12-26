using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// Projected net worth in today's money at one point, a year apart or at the end.
/// </summary>
public class ProjectionPoint
{
    /// <summary>
    /// The first day of the month it's for.
    /// </summary>
    [Description("The first day of the month it's for")]
    public DateOnly On { get; init; }

    /// <summary>
    /// The user's age then.
    /// </summary>
    [Description("The user's age then")]
    public int Age { get; init; }

    /// <summary>
    /// The bottom of the range most simulated runs are in.
    /// </summary>
    [Description("The bottom of the range most simulated runs are in")]
    public decimal Low { get; init; }

    /// <summary>
    /// At the chosen growth.
    /// </summary>
    [Description("Net worth at the chosen growth")]
    public decimal Middle { get; init; }

    /// <summary>
    /// The top of the range most simulated runs are in.
    /// </summary>
    [Description("The top of the range most simulated runs are in")]
    public decimal High { get; init; }

    /// <summary>
    /// At the chosen growth, the home and its mortgages left out.
    /// </summary>
    [Description("Net worth at the chosen growth without the home and its mortgages")]
    public decimal WithoutHome { get; init; }
}
