using System.ComponentModel;
using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// A one-off amount the user plans to take out, e.g. a house deposit or a pension's tax-free cash.
/// </summary>
public class ProjectionWithdrawal
{
    /// <summary>
    /// The longest name.
    /// </summary>
    public const int MaxNameLength = 60;

    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("What it's called")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// How much, in today's money.
    /// </summary>
    [Description("How much to take out, in today's money")]
    public decimal Amount { get; set; }

    /// <summary>
    /// The age it's taken at.
    /// </summary>
    [Description("The age to take it at, from 18 to 100")]
    public int Age { get; set; }

    /// <summary>
    /// The kind of asset it comes from. Cash covers what the rest can't.
    /// </summary>
    [Description("The kind of asset it comes from, cash covering what that can't")]
    public AssetKind TakenFrom { get; set; } = AssetKind.Cash;

    /// <summary>
    /// Whether it's moved to cash rather than spent.
    /// </summary>
    [Description("Whether it's moved to cash rather than spent")]
    public bool IsKeptAsCash { get; set; }
}
