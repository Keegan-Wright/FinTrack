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

    /// <summary>
    /// Whether it's an ISA, so money paid into it counts against its owner's ISA allowance. Only for cash or
    /// investments.
    /// </summary>
    [Description("Whether the asset is an ISA, only for cash or investments")]
    public bool IsIsa { get; set; }

    /// <summary>
    /// The household member the asset belongs to, null for the household as a whole. Only its owner can change it, it's
    /// left as it is when someone it's shared with saves it.
    /// </summary>
    [Description("The household member the asset belongs to, null for the household as a whole")]
    public Guid? BelongsToHouseholdMemberId { get; set; }

    /// <summary>
    /// The day the user got it, from when its running costs count in its total. Null to count from the day it was
    /// added. Not after today.
    /// </summary>
    [Description("The day the user got the asset, its running costs counting from then, empty for when it was added")]
    public DateOnly? OwnedSince { get; set; }

    /// <summary>
    /// What's added to it each month without going through the user's bank, such as pension contributions from pay.
    /// Null for none.
    /// </summary>
    [Description("What's added to the asset each month outside the user's bank, e.g. pension from pay, empty for none")]
    public decimal? AddedEachMonth { get; set; }
}
