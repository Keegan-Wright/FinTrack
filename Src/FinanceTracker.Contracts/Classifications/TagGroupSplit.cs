using System.ComponentModel;

namespace FinanceTracker.Contracts.Classifications;

/// <summary>
/// The share of money in the user aims to put towards needs, wants and savings, in percent, adding up to 100.
/// </summary>
public class TagGroupSplit
{
    /// <summary>
    /// The share for needs, in percent.
    /// </summary>
    [Description("Share of money in for needs, in percent")]
    public required int Needs { get; set; }

    /// <summary>
    /// The share for wants, in percent.
    /// </summary>
    [Description("Share of money in for wants, in percent")]
    public required int Wants { get; set; }

    /// <summary>
    /// The share for savings, in percent.
    /// </summary>
    [Description("Share of money in for savings, in percent")]
    public required int Savings { get; set; }
}
