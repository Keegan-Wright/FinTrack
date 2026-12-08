using System.ComponentModel;

namespace FinanceTracker.Contracts.Reports.Groups;

/// <summary>
/// One month of the <see cref="TagGroupReport"/>. Amounts are spent, so positive, less any money back with the same
/// tags, never below 0.
/// </summary>
public class TagGroupReportMonth
{
    /// <summary>
    /// The year the month is in.
    /// </summary>
    public required int Year { get; init; }

    /// <summary>
    /// The month, 1 to 12.
    /// </summary>
    public required int MonthNumber { get; init; }

    /// <summary>
    /// Its first day.
    /// </summary>
    public required DateOnly Start { get; init; }

    /// <summary>
    /// Its last day.
    /// </summary>
    public required DateOnly End { get; init; }

    /// <summary>
    /// Money in, leaving out transfers.
    /// </summary>
    [Description("Money in, leaving out transfers")]
    public required decimal MoneyIn { get; init; }

    /// <summary>
    /// Spent with a tag grouped as a need.
    /// </summary>
    [Description("Spent with a tag grouped as a need")]
    public required decimal Needs { get; init; }

    /// <summary>
    /// Spent with a tag grouped as a want.
    /// </summary>
    [Description("Spent with a tag grouped as a want")]
    public required decimal Wants { get; init; }

    /// <summary>
    /// Money out with a tag grouped as savings, transfers to the user's own accounts included.
    /// </summary>
    [Description("Money out with a tag grouped as savings, transfers included")]
    public required decimal Savings { get; init; }

    /// <summary>
    /// The rest of the spending, with no grouped tag.
    /// </summary>
    [Description("Spending with no grouped tag")]
    public required decimal Other { get; init; }
}
