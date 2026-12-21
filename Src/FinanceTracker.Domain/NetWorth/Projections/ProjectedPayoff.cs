namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// A debt the projection pays off.
/// </summary>
/// <param name="Name">The debt's name.</param>
/// <param name="On">The first day of the month it's paid off.</param>
public sealed record ProjectedPayoff(string Name, DateOnly On);
