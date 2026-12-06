using System.ComponentModel;

namespace FinanceTracker.Contracts.Health;

/// <summary>
/// The dashboard's health figures, each month's and today's runway, with any pointers, see
/// <see cref="Services.IHealthService.GetHealthAsync"/>.
/// </summary>
public class HealthFigures
{
    /// <summary>
    /// Up to the last 12 finished months, oldest first, from the first with a transaction. The last is the one the
    /// figures are for.
    /// </summary>
    [Description("Up to the last 12 finished months, oldest first")]
    public IList<HealthMonth> Months { get; init; } = [];

    /// <summary>
    /// What could be got at today, every account that isn't a card, after pending.
    /// </summary>
    [Description("Easy access money today, every account that isn't a card, after pending")]
    public decimal EasyAccessNow { get; init; }

    /// <summary>
    /// How many months <see cref="EasyAccessNow"/> would last at the last month's average, to one decimal place. Null
    /// when nothing was spent.
    /// </summary>
    [Description("How many months today's easy access money would last, empty when nothing was spent")]
    public decimal? RunwayNow { get; init; }

    /// <summary>
    /// Whether runway goes by needs, when some tags are grouped, or else by all spending.
    /// </summary>
    [Description("Whether runway goes by needs rather than all spending")]
    public bool RunwayByNeeds { get; init; }

    /// <summary>
    /// Short plain notes on figures past a fixed line, e.g. "Runway under 3 months". Never advice.
    /// </summary>
    [Description("Short notes on figures past a fixed line")]
    public IList<string> Pointers { get; init; } = [];
}
