namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Net worth in today's money at one point of a projection, a year apart or at its end.
/// </summary>
/// <param name="On">The first day of the month it's for.</param>
/// <param name="Age">The user's age then.</param>
/// <param name="Low">With growth 2 points lower.</param>
/// <param name="Middle">At the chosen growth.</param>
/// <param name="High">With growth 2 points higher.</param>
/// <param name="WithoutHome">At the chosen growth, the home and its mortgages left out.</param>
public sealed record ProjectionYear(DateOnly On, int Age, decimal Low, decimal Middle, decimal High,
    decimal WithoutHome);
