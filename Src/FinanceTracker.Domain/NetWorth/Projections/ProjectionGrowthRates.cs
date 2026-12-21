using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// The yearly growth the user expects for each kind of asset, as a percentage before inflation. A kind left empty
/// follows inflation, so it holds its value in today's money. Cash in bank accounts grows at the cash rate.
/// </summary>
/// <param name="Property">A home or other property.</param>
/// <param name="Pension">A pension.</param>
/// <param name="Investments">Investments.</param>
/// <param name="Vehicle">A vehicle, often negative.</param>
/// <param name="Cash">Cash, bank accounts included.</param>
/// <param name="Other">Anything else.</param>
public sealed record ProjectionGrowthRates(decimal? Property, decimal? Pension, decimal? Investments,
    decimal? Vehicle, decimal? Cash, decimal? Other)
{
    /// <summary>
    /// The lowest yearly rate, a loss of half a year.
    /// </summary>
    public const decimal Lowest = -50;

    /// <summary>
    /// The highest yearly rate.
    /// </summary>
    public const decimal Highest = 50;

    /// <summary>
    /// Every kind following inflation.
    /// </summary>
    public static ProjectionGrowthRates FollowingInflation { get; } = new(null, null, null, null, null, null);

    /// <summary>
    /// The rate chosen for <paramref name="kind"/>, null when it follows inflation.
    /// </summary>
    /// <param name="kind">The kind of asset.</param>
    public decimal? For(AssetKind kind) => kind switch
    {
        AssetKind.Property => Property,
        AssetKind.Pension => Pension,
        AssetKind.Investments => Investments,
        AssetKind.Vehicle => Vehicle,
        AssetKind.Cash => Cash,
        _ => Other
    };
}
