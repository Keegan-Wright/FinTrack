using System.ComponentModel;
using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// The yearly growth expected for one kind of asset, before inflation, and how far it strays.
/// </summary>
public class ProjectionGrowthRate
{
    /// <summary>
    /// The kind of asset. Cash covers bank accounts too.
    /// </summary>
    [Description("The kind of asset, cash covering bank accounts too")]
    public AssetKind Kind { get; set; }

    /// <summary>
    /// The yearly rate as a percentage, before inflation. Null to follow inflation.
    /// </summary>
    [Description("The yearly growth as a percentage before inflation, empty to follow inflation")]
    public decimal? Rate { get; set; }

    /// <summary>
    /// How far growth strays from the rate in a typical year, in percentage points. Null for the rough figure the
    /// kind starts with, 0 for never.
    /// </summary>
    [Description("How many percentage points growth strays from the rate in a typical year, empty for a rough figure")]
    public decimal? Swing { get; set; }
}
