using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What each kind of asset multiplies by in a month, steadily at the user's rate or straying from it by the kind's
/// swing. Straying, half the months do better than the rate and half worse, so the rate stays the middle.
/// </summary>
internal sealed class ProjectionGrowth
{
    /// <summary>
    /// The most any kind's number is, so one can be looked up by it.
    /// </summary>
    private const int LastKind = (int)AssetKind.Other;

    private readonly double[] _rates = new double[LastKind + 1];
    private readonly double[] _swings = new double[LastKind + 1];

    /// <param name="assumptions">How the projection expects things to go.</param>
    public ProjectionGrowth(ProjectionAssumptions assumptions)
    {
        Steady = new double[LastKind + 1];

        foreach (AssetKind kind in Enum.GetValues<AssetKind>())
        {
            decimal rate = assumptions.GrowthRates.For(kind) ?? assumptions.Inflation;
            double swing = (double)assumptions.Swings.For(kind);

            // Logs, so a month's growth adds up to a year's and a value can't go below 0
            _rates[(int)kind] = Math.Log(1 + (double)rate / 100) / 12;
            _swings[(int)kind] = Math.Log(1 + swing / 100) / Math.Sqrt(12);
            Steady[(int)kind] = Math.Exp(_rates[(int)kind]);
        }
    }

    /// <summary>
    /// What each kind multiplies by at the user's rates, by the kind's number.
    /// </summary>
    public double[] Steady { get; }

    /// <summary>
    /// Fills <paramref name="better"/> with a random month's growth and <paramref name="worse"/> with its mirror
    /// image, as far the other way. Pairs keep the runs evenly spread around the user's rates.
    /// </summary>
    /// <param name="random">Where the month's luck comes from. Always takes the same number of values.</param>
    /// <param name="better">Filled with the month's growth, by the kind's number.</param>
    /// <param name="worse">Filled with the mirror image.</param>
    public void Stray(Random random, Span<double> better, Span<double> worse)
    {
        (double markets, double property) = TwoNormals(random);
        (double vehicles, double cash) = TwoNormals(random);
        (double other, _) = TwoNormals(random);

        // Pensions are mostly in the same markets as investments, so they rise and fall together
        Fill(AssetKind.Investments, markets, better, worse);
        Fill(AssetKind.Pension, markets, better, worse);
        Fill(AssetKind.Property, property, better, worse);
        Fill(AssetKind.Vehicle, vehicles, better, worse);
        Fill(AssetKind.Cash, cash, better, worse);
        Fill(AssetKind.Other, other, better, worse);
    }

    /// <summary>
    /// Sets a kind's month.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="luck">How lucky the month is, 0 for the user's rate and 1 for a whole swing above it.</param>
    /// <param name="better">Where the month's growth goes.</param>
    /// <param name="worse">Where the mirror image goes.</param>
    private void Fill(AssetKind kind, double luck, Span<double> better, Span<double> worse)
    {
        int i = (int)kind;

        if (_swings[i] == 0)
        {
            better[i] = Steady[i];
            worse[i] = Steady[i];

            return;
        }

        double strayed = Math.Exp(_swings[i] * luck);
        better[i] = Steady[i] * strayed;
        worse[i] = Steady[i] / strayed;
    }

    /// <summary>
    /// Two independent values from a normal distribution, by the Box-Muller transform.
    /// </summary>
    /// <param name="random">Where they come from.</param>
    private static (double First, double Second) TwoNormals(Random random)
    {
        double distance = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble()));
        (double sin, double cos) = Math.SinCos(2 * Math.PI * random.NextDouble());

        return (distance * cos, distance * sin);
    }
}
