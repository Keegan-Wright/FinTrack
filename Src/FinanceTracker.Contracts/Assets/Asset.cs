using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// Something the user owns that isn't synced, e.g. their home or a pension, with what it's worth and its history.
/// </summary>
public class Asset
{
    /// <summary>
    /// Unique identifier for the asset.
    /// </summary>
    [Description("Unique identifier for the asset")]
    public Guid Id { get; init; }

    /// <summary>
    /// The asset's name.
    /// </summary>
    [Description("The asset's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    [Description("What the asset is: property, pension, investments, vehicle, cash or other")]
    public AssetKind Kind { get; init; }

    /// <summary>
    /// What it's worth now, its latest value.
    /// </summary>
    [Description("What the asset is worth now")]
    public decimal Value { get; init; }

    /// <summary>
    /// The day of its latest value.
    /// </summary>
    [Description("The day of the asset's latest value")]
    public DateOnly ValuedOn { get; init; }

    /// <summary>
    /// How many months after its latest value the user is reminded to update it, null for no reminder.
    /// </summary>
    [Description("How many months after its latest value the user is reminded to update it")]
    public int? RemindEveryMonths { get; init; }

    /// <summary>
    /// The day the user is next reminded to update its value, null with no reminder.
    /// </summary>
    [Description("When the user is next reminded to update its value")]
    public DateOnly? UpdateDueOn { get; init; }

    /// <summary>
    /// Whether it's time to update its value.
    /// </summary>
    [Description("Whether it's time to update the asset's value")]
    public bool IsUpdateDue { get; init; }

    /// <summary>
    /// The first and last name of whoever shares it with the user, null when it's their own.
    /// </summary>
    [Description("Who shares the asset with the user, empty when it's their own")]
    public string? SharedBy { get; init; }

    /// <summary>
    /// Whether the user can edit it and update its value. That's their own, or one shared with changes allowed. Only
    /// its owner deletes it.
    /// </summary>
    [Description("Whether the user can edit the asset and update its value")]
    public bool CanChange { get; init; } = true;

    /// <summary>
    /// Its values, oldest first. Each holds from its day until the next.
    /// </summary>
    [Description("The asset's values, oldest first")]
    public List<AssetValue> Values { get; init; } = [];
}
