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
    /// What it's worth now. Its latest value, with what linked transactions moved in or out since.
    /// </summary>
    [Description("What the asset is worth now, with linked payments since its latest value")]
    public decimal Value { get; init; }

    /// <summary>
    /// The day of its latest value given.
    /// </summary>
    [Description("The day of the asset's latest value given")]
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
    /// Whether it's an ISA, so money paid into it counts against its owner's ISA allowance.
    /// </summary>
    [Description("Whether the asset is an ISA")]
    public bool IsIsa { get; init; }

    /// <summary>
    /// For an ISA, what the user says they paid in from elsewhere, by tax year, oldest first.
    /// </summary>
    [Description("For an ISA, what was paid in from elsewhere, by tax year")]
    public List<AssetIsaPaidElsewhere> IsaPaidElsewhere { get; init; } = [];

    /// <summary>
    /// Its values, oldest first. Each holds from its day until the next.
    /// </summary>
    [Description("The asset's values, oldest first")]
    public List<AssetValue> Values { get; init; } = [];

    /// <summary>
    /// What it was worth on each day that changed, oldest first. The values given it, with what linked transactions
    /// moved in or out since each.
    /// </summary>
    [Description("What the asset was worth each day that changed, with linked payments, oldest first")]
    public List<AssetValue> History { get; init; } = [];

    /// <summary>
    /// The transactions linked to it on accounts the user sees, latest first. Each adds to its value from its day
    /// until a value is given on a later day.
    /// </summary>
    [Description("Transactions that paid money into the asset or took it out, latest first")]
    public List<AssetPaymentItem> Payments { get; init; } = [];

    /// <summary>
    /// What the user's payday allocation put into it, latest first. Another person's payday lines count in
    /// <see cref="Value"/> but aren't listed.
    /// </summary>
    [Description("What the user's payday allocation put into it, latest first")]
    public List<AssetPaydayItem> PaydayPayments { get; init; } = [];

    /// <summary>
    /// The household member the asset belongs to, null when it's the household's as a whole.
    /// </summary>
    [Description("The household member the asset belongs to, null when it's the household's as a whole")]
    public Guid? BelongsToHouseholdMemberId { get; init; }

    /// <summary>
    /// Whether the asset shows in the user's chosen view, false for one Just me leaves out as it belongs to someone
    /// else. Lists still give it, so it can be picked and named.
    /// </summary>
    [Description("Whether the asset shows in the user's chosen view, Just me leaving out what belongs to someone else")]
    public bool IsInView { get; init; } = true;

    /// <summary>
    /// The day the user got it, null when they haven't said.
    /// </summary>
    [Description("The day the user got the asset, empty when they haven't said")]
    public DateOnly? OwnedSince { get; init; }

    /// <summary>
    /// What's added to it each month without going through the user's bank, null for none.
    /// </summary>
    [Description("What's added to the asset each month outside the user's bank, empty for none")]
    public decimal? AddedEachMonth { get; init; }

    /// <summary>
    /// What it costs to own.
    /// </summary>
    [Description("What the asset costs to own, e.g. fuel, insurance and repairs")]
    public AssetRunningCosts RunningCosts { get; init; } = new();
}
