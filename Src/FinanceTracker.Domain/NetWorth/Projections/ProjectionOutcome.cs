namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Where a projection gets to.
/// </summary>
/// <param name="Years">Today, each year after and the end, oldest first.</param>
/// <param name="Payoffs">The debts paid off on the way, soonest first.</param>
/// <param name="Breakdown">What takes net worth from today's to the end.</param>
/// <param name="GoalInTen">How many simulated runs in 10 reach the goal, null without one or when its age isn't one of
/// those ahead.</param>
public sealed record ProjectionOutcome(IReadOnlyList<ProjectionYear> Years, IReadOnlyList<ProjectedPayoff> Payoffs,
    ProjectionBreakdown Breakdown, int? GoalInTen);
