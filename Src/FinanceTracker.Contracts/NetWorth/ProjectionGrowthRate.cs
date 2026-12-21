using System.ComponentModel;
using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// The yearly growth expected for one kind of asset, before inflation.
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
}
