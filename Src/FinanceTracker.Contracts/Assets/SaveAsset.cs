using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// Changes to an asset, see <c>SaveAssetValidator</c>. Its value is changed with <see cref="SetAssetValue"/>.
/// </summary>
public class SaveAsset
{
    /// <summary>
    /// The asset's name.
    /// </summary>
    [Description("The asset's name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// What it is.
    /// </summary>
    [Description("What the asset is")]
    public AssetKind Kind { get; set; } = AssetKind.Property;

    /// <summary>
    /// How many months after its latest value to remind the user to update it, null for no reminder.
    /// </summary>
    [Description("How many months after its latest value to remind the user to update it, null for none")]
    public int? RemindEveryMonths { get; set; } = 3;
}
