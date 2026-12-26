namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// How a projection expects things to go.
/// </summary>
/// <param name="Inflation">Yearly inflation, as a percentage.</param>
/// <param name="GrowthRates">How each kind of asset grows.</param>
/// <param name="AddFreedPayments">Whether a debt's monthly payment is added to saving once it's paid off.</param>
public sealed record ProjectionAssumptions(decimal Inflation, ProjectionGrowthRates GrowthRates,
    bool AddFreedPayments)
{
    /// <summary>
    /// How far each kind strays from its growth rate.
    /// </summary>
    public ProjectionSwings Swings { get; init; } = ProjectionSwings.AsTheyStart;

    /// <summary>
    /// Whether what's added to assets each month rises with inflation. When it doesn't, it buys less each year.
    /// </summary>
    public bool AddedRises { get; init; } = true;

    /// <summary>
    /// The one-off amounts taken out. Those due by today or after the end are left out.
    /// </summary>
    public IReadOnlyList<ProjectionWithdrawal> Withdrawals { get; init; } = [];

    /// <summary>
    /// What the user would like to have by an age, null for no goal.
    /// </summary>
    public ProjectionGoal? Goal { get; init; }
}
