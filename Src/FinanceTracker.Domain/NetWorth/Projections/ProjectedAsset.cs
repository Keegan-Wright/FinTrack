using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// An asset as a projection starts with it.
/// </summary>
/// <param name="Kind">What it is, which says how it grows.</param>
/// <param name="Value">What it's worth today.</param>
/// <param name="AddedEachMonth">What's added to it each month outside the user's bank, in today's money.</param>
/// <param name="IsHome">Whether it's a property, left out of the figure without the home.</param>
public sealed record ProjectedAsset(AssetKind Kind, decimal Value, decimal AddedEachMonth, bool IsHome);
