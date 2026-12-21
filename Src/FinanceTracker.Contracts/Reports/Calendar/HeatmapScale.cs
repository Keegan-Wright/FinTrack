namespace FinanceTracker.Contracts.Reports.Calendar;

/// <summary>
/// How dark each day is on the calendar heatmap. Days with spending are split into four equal shares by what was
/// spent, so a few big days don't wash the rest out. The day spent most on is always the darkest, and a day with
/// nothing spent is level 0.
/// </summary>
public sealed class HeatmapScale
{
    /// <summary>
    /// The darkest level.
    /// </summary>
    public const int Levels = 4;

    private readonly decimal[] _tops;

    /// <param name="spent">What was spent on each day with spending.</param>
    public HeatmapScale(IEnumerable<decimal> spent)
    {
        ArgumentNullException.ThrowIfNull(spent);

        List<decimal> sorted = spent.Where(static x => x > 0).Order().ToList();
        _tops = new decimal[Levels];

        if (sorted.Count == 0)
        {
            return;
        }

        for (int level = 1; level <= Levels; level++)
        {
            int index = (int)Math.Ceiling(sorted.Count * level / (double)Levels) - 1;
            _tops[level - 1] = sorted[Math.Max(index, 0)];
        }
    }

    /// <summary>
    /// The most a day at each level spent, from level 1 to <see cref="Levels"/>.
    /// </summary>
    public IReadOnlyList<decimal> Tops => _tops;

    /// <summary>
    /// The level for a day, 0 for nothing spent, up to <see cref="Levels"/>.
    /// </summary>
    /// <param name="spent">What was spent that day.</param>
    public int LevelOf(decimal spent)
    {
        if (spent <= 0)
        {
            return 0;
        }

        int found = Levels;

        for (int level = 1; level < Levels; level++)
        {
            if (spent <= _tops[level - 1])
            {
                found = level;
                break;
            }
        }

        // With few days, shares can end at the same amount. The day takes the darkest of them.
        while (found < Levels && _tops[found] == _tops[found - 1])
        {
            found++;
        }

        return found;
    }
}
