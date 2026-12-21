namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// How a projection expects things to go.
/// </summary>
/// <param name="Inflation">Yearly inflation, as a percentage.</param>
/// <param name="GrowthRates">How each kind of asset grows.</param>
/// <param name="AddFreedPayments">Whether a debt's monthly payment is added to saving once it's paid off.</param>
public sealed record ProjectionAssumptions(decimal Inflation, ProjectionGrowthRates GrowthRates,
    bool AddFreedPayments);
