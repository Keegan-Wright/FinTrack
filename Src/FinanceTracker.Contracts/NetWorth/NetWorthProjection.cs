using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// Net worth carried forward to the user's target age in today's money, an estimate with no tax or pension rules.
/// </summary>
public class NetWorthProjection
{
    /// <summary>
    /// What it assumes, as saved.
    /// </summary>
    [Description("What the projection assumes")]
    public ProjectionSettings Settings { get; init; } = new();

    /// <summary>
    /// Whether the user has yet to say when they were born, so there's nothing projected.
    /// </summary>
    [Description("Whether the user has yet to say when they were born, so nothing is projected")]
    public bool NeedsBornIn { get; init; }

    /// <summary>
    /// Whether the user is already at or past the target age, so there's nothing projected.
    /// </summary>
    [Description("Whether the user is already at or past the target age, so nothing is projected")]
    public bool IsPastTargetAge { get; init; }

    /// <summary>
    /// The age it runs to, the what if's years included.
    /// </summary>
    [Description("The age it runs to")]
    public int TargetAge { get; init; }

    /// <summary>
    /// What it saves a month in today's money, the what if's extra included.
    /// </summary>
    [Description("What it saves a month in today's money")]
    public decimal MonthlySaving { get; init; }

    /// <summary>
    /// The last 12 full months' money in less money out, payments into assets added back. Null without any.
    /// </summary>
    [Description("The last 12 full months' average money in less money out, empty without any history")]
    public decimal? WorkedOutSaving { get; init; }

    /// <summary>
    /// How many months <see cref="WorkedOutSaving"/> comes from, up to 12.
    /// </summary>
    [Description("How many months the worked out saving comes from, up to 12")]
    public int WorkedOutMonths { get; init; }

    /// <summary>
    /// How many points either side of the chosen growth the band runs.
    /// </summary>
    [Description("How many points either side of the chosen growth the low and high run")]
    public decimal BandPoints { get; init; }

    /// <summary>
    /// Today, each year after and the end, oldest first.
    /// </summary>
    [Description("Projected net worth today, each year after and at the target age")]
    public List<ProjectionPoint> Points { get; init; } = [];

    /// <summary>
    /// The debts paid off on the way, soonest first.
    /// </summary>
    [Description("The debts paid off on the way, soonest first")]
    public List<ProjectionPayoff> Payoffs { get; init; } = [];

    /// <summary>
    /// Whether a home is counted, so the figure without it differs.
    /// </summary>
    [Description("Whether a home is counted, so the figure without it differs")]
    public bool HasHome { get; init; }
}
