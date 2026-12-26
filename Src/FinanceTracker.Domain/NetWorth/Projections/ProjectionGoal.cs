namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// A net worth the user would like to have by an age.
/// </summary>
/// <param name="Amount">How much, in today's money.</param>
/// <param name="Age">The age, on the month they reach it.</param>
/// <param name="LeavesHomeOut">Whether the home and its mortgages are left out of what's counted.</param>
public sealed record ProjectionGoal(decimal Amount, int Age, bool LeavesHomeOut);
