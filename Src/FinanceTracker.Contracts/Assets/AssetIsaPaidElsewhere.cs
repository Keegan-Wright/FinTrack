using System.ComponentModel;

namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What the user says they paid into an ISA asset in one tax year from somewhere FinTrack doesn't see.
/// </summary>
public class AssetIsaPaidElsewhere
{
    /// <summary>
    /// The year the tax year starts in, e.g. 2026 for 6 April 2026 to 5 April 2027.
    /// </summary>
    [Description("The year the tax year starts in")]
    public required int StartYear { get; init; }

    /// <summary>
    /// What was paid in.
    /// </summary>
    [Description("What was paid in from elsewhere that tax year")]
    public required decimal Amount { get; init; }
}
