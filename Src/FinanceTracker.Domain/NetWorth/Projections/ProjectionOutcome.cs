namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Where a projection gets to.
/// </summary>
/// <param name="Years">Today, each year after and the end, oldest first.</param>
/// <param name="Payoffs">The debts paid off on the way, soonest first.</param>
public sealed record ProjectionOutcome(IReadOnlyList<ProjectionYear> Years, IReadOnlyList<ProjectedPayoff> Payoffs);
