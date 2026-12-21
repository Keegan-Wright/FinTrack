namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What a projection starts from today.
/// </summary>
/// <param name="Cash">Bank accounts and cards added up, debts linked to an account left out.</param>
/// <param name="Assets">The assets.</param>
/// <param name="Debts">The debts, including those linked to an account.</param>
/// <param name="MonthlySaving">What's saved a month, in today's money.</param>
public sealed record ProjectionInputs(decimal Cash, IReadOnlyList<ProjectedAsset> Assets,
    IReadOnlyList<ProjectedDebt> Debts, decimal MonthlySaving);
