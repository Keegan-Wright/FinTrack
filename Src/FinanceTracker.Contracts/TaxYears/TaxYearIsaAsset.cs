using System.ComponentModel;

namespace FinanceTracker.Contracts.TaxYears;

/// <summary>
/// One ISA kept as an asset in a <see cref="TaxYearSummary"/>, e.g. a stocks and shares ISA the bank can't share.
/// </summary>
public class TaxYearIsaAsset
{
    /// <summary>
    /// The asset.
    /// </summary>
    [Description("The asset's id")]
    public required Guid AssetId { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    [Description("The asset's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What was paid in during the tax year, <see cref="PaidElsewhere"/> included.
    /// </summary>
    [Description("What was paid into the ISA in the tax year, including what was paid in from elsewhere")]
    public required decimal Amount { get; init; }

    /// <summary>
    /// What the user says they paid in from somewhere FinTrack doesn't see, part of <see cref="Amount"/>.
    /// </summary>
    [Description("What the user says they paid in from somewhere FinTrack doesn't see")]
    public required decimal PaidElsewhere { get; init; }
}
