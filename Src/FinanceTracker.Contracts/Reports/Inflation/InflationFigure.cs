using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// What something cost a year earlier and costs in the dates looked at. Amounts are positive.
/// </summary>
public class InflationFigure
{
    /// <summary>
    /// What it cost a year earlier.
    /// </summary>
    [Description("What it cost a year earlier")]
    public required decimal Before { get; init; }

    /// <summary>
    /// What it costs in the dates looked at.
    /// </summary>
    [Description("What it costs in the dates looked at")]
    public required decimal Now { get; init; }

    /// <summary>
    /// How much more it costs, less than 0 for less.
    /// </summary>
    [Description("How much more it costs, less than 0 for less")]
    public decimal Change => Now - Before;

    /// <summary>
    /// The change as a percentage of what it cost before, to one decimal place. Null when it cost nothing then.
    /// </summary>
    [Description("The change as a percentage of what it cost before")]
    public decimal? ChangePercent
    {
        get
        {
            if (Before <= 0)
            {
                return null;
            }

            return Math.Round(Change / Before * 100, 1, MidpointRounding.AwayFromZero);
        }
    }
}
