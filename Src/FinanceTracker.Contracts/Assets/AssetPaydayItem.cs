using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// Money a line of the user's payday allocation put into an asset, the month its line was ticked off.
/// </summary>
public class AssetPaydayItem
{
    /// <summary>
    /// The line's name, e.g. <c>Pension top-up</c>.
    /// </summary>
    [Description("The payday line's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What it added to the asset's value.
    /// </summary>
    [Description("What it added to the asset's value")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The day its money was moved, seen leaving the account or ticked off.
    /// </summary>
    [Description("The day its money was moved")]
    public DateOnly On { get; init; }
}
