using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// How far each kind of asset's growth strays from the user's rate in a typical year, in percentage points. About two
/// years in three land within it. A kind left empty uses its starting figure, and 0 means it never strays. Cash in
/// bank accounts uses the cash swing.
/// </summary>
/// <param name="Property">A home or other property.</param>
/// <param name="Pension">A pension.</param>
/// <param name="Investments">Investments.</param>
/// <param name="Vehicle">A vehicle.</param>
/// <param name="Cash">Cash, bank accounts included.</param>
/// <param name="Other">Anything else.</param>
public sealed record ProjectionSwings(decimal? Property, decimal? Pension, decimal? Investments, decimal? Vehicle,
    decimal? Cash, decimal? Other)
{
    /// <summary>
    /// The largest swing.
    /// </summary>
    public const decimal Highest = 50;

    /// <summary>
    /// Every kind at its starting figure.
    /// </summary>
    public static ProjectionSwings AsTheyStart { get; } = new(null, null, null, null, null, null);

    /// <summary>
    /// The swing for <paramref name="kind"/>, its starting figure when the user hasn't chosen one.
    /// </summary>
    /// <param name="kind">The kind of asset.</param>
    public decimal For(AssetKind kind) => Chosen(kind) ?? StartingFigure(kind);

    /// <summary>
    /// The rough figure a kind starts with. Round numbers to begin from, not taken from anywhere.
    /// </summary>
    /// <param name="kind">The kind of asset.</param>
    public static decimal StartingFigure(AssetKind kind) => kind switch
    {
        AssetKind.Investments => 15,
        AssetKind.Pension => 10,
        AssetKind.Property => 8,
        AssetKind.Cash => 1,
        _ => 5
    };

    /// <summary>
    /// The swing the user chose for <paramref name="kind"/>, null when they haven't.
    /// </summary>
    /// <param name="kind">The kind of asset.</param>
    private decimal? Chosen(AssetKind kind) => kind switch
    {
        AssetKind.Property => Property,
        AssetKind.Pension => Pension,
        AssetKind.Investments => Investments,
        AssetKind.Vehicle => Vehicle,
        AssetKind.Cash => Cash,
        _ => Other
    };
}
