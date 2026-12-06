using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Compare;

/// <summary>
/// What was spent on a category in each of two months. Amounts spent are positive.
/// </summary>
public class CategoryComparisonRow
{
    /// <summary>
    /// The tag or bank category, or "Total".
    /// </summary>
    [Description("The tag or bank category")]
    public required string Category { get; init; }

    /// <summary>
    /// Spent in the month looked at.
    /// </summary>
    [Description("Spent in the month looked at")]
    public required decimal Spent { get; init; }

    /// <summary>
    /// Spent in the month compared with.
    /// </summary>
    [Description("Spent in the month compared with")]
    public required decimal AgainstSpent { get; init; }

    /// <summary>
    /// How much more was spent, less than 0 for less.
    /// </summary>
    [Description("Spent less what was spent in the month compared with")]
    public decimal Change => Spent - AgainstSpent;

    /// <summary>
    /// The change as a whole percentage of the month compared with, null when nothing was spent then.
    /// </summary>
    [Description("The change as a percentage, empty when nothing was spent in the month compared with")]
    public int? ChangePercent
    {
        get
        {
            if (AgainstSpent <= 0)
            {
                return null;
            }

            return (int)Math.Round(Change / AgainstSpent * 100, MidpointRounding.AwayFromZero);
        }
    }
}
