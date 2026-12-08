using System.ComponentModel;
using FinanceTracker.Contracts.Classifications;

namespace FinanceTracker.Contracts.Reports.Groups;

/// <summary>
/// Money in and what went on needs, wants and savings, month by month, against the user's split.
/// </summary>
public class TagGroupReport
{
    /// <summary>
    /// The split the user aims for.
    /// </summary>
    [Description("The share of money in the user aims for in each group")]
    public required TagGroupSplit Split { get; init; }

    /// <summary>
    /// Whether any tag the user can see is in a group. Without one every month is all other spending.
    /// </summary>
    [Description("Whether any tag is in a group")]
    public required bool HasGroupedTags { get; init; }

    /// <summary>
    /// Each month with money in or out, oldest first. A month is the user's pay period named after it.
    /// </summary>
    [Description("Each month with money in or out, oldest first")]
    public IList<TagGroupReportMonth> Months { get; init; } = [];
}
