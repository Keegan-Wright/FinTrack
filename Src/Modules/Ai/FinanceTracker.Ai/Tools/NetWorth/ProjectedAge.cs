namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// The projected net worth at one age, in today's money.
/// </summary>
/// <param name="Age">The user's age.</param>
/// <param name="Low">With growth a little lower.</param>
/// <param name="Middle">With the growth assumed.</param>
/// <param name="High">With growth a little higher.</param>
public sealed record ProjectedAge(int Age, decimal Low, decimal Middle, decimal High);
