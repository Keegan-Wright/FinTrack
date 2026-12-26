using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Many runs of the same projection side by side, each with its own good and bad months. The months luck is the same
/// every time, so the same projection always gives the same figures, and a later target age keeps the years before it
/// as they were.
/// </summary>
internal sealed class ProjectionSimulation
{
    /// <summary>
    /// How many runs there are, in mirrored pairs.
    /// </summary>
    public const int Runs = 2_000;

    /// <summary>
    /// Where the luck starts from. Any number does, as long as it stays the same.
    /// </summary>
    private const int Seed = 184;

    private readonly Random _random = new(Seed);
    private readonly ProjectionGrowth _growth;
    private readonly ProjectionRun[] _runs;
    private readonly double[] _sorted = new double[Runs];

    /// <param name="inputs">What each run starts from.</param>
    /// <param name="growth">How assets grow.</param>
    public ProjectionSimulation(ProjectionInputs inputs, ProjectionGrowth growth)
    {
        _growth = growth;
        _runs = Enumerable.Range(0, Runs).Select(_ => new ProjectionRun(inputs)).ToArray();
    }

    /// <summary>
    /// Moves every run on a month.
    /// </summary>
    /// <param name="month">The month they move to.</param>
    public void Step(ProjectionMonth month)
    {
        Span<double> better = stackalloc double[(int)AssetKind.Other + 1];
        Span<double> worse = stackalloc double[(int)AssetKind.Other + 1];

        for (int i = 0; i < _runs.Length; i += 2)
        {
            _growth.Stray(_random, better, worse);
            _runs[i].Step(month, better);
            _runs[i + 1].Step(month, worse);
        }
    }

    /// <summary>
    /// The net worths the middle <paramref name="inTen"/> in 10 runs are between.
    /// </summary>
    /// <param name="month">The month they've got to.</param>
    /// <param name="inTen">How many runs in 10 are between them.</param>
    public (double Low, double High) Range(ProjectionMonth month, int inTen)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            _sorted[i] = _runs[i].NetWorth(month);
        }

        Array.Sort(_sorted);
        int below = Runs * (10 - inTen) / 20;

        return (_sorted[below], _sorted[Runs - 1 - below]);
    }

    /// <summary>
    /// The share of runs with at least the goal's amount, from 0 to 1.
    /// </summary>
    /// <param name="month">The month they've got to.</param>
    /// <param name="goal">The goal.</param>
    public double ShareReaching(ProjectionMonth month, ProjectionGoal goal)
    {
        double amount = (double)goal.Amount;

        int reaching = goal.LeavesHomeOut
            ? _runs.Count(x => x.WithoutHome(month) >= amount)
            : _runs.Count(x => x.NetWorth(month) >= amount);

        return (double)reaching / Runs;
    }
}
