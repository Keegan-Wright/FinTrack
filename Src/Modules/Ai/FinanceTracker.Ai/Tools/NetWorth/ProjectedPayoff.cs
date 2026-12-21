namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// A debt the projection pays off before the age it looks ahead to.
/// </summary>
/// <param name="Name">The debt's name.</param>
/// <param name="On">The month it's paid off.</param>
/// <param name="Age">The user's age then.</param>
public sealed record ProjectedPayoff(string Name, DateOnly On, int Age);
