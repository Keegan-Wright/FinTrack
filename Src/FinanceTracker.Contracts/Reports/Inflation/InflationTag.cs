using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// A tag or bank category spent on in both periods, with all that was spent on it in each.
/// </summary>
public class InflationTag : InflationFigure
{
    /// <summary>
    /// The tag or bank category.
    /// </summary>
    [Description("The tag or bank category")]
    public required string Tag { get; init; }
}
