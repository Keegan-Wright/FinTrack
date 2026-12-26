namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// The net worth the user would like by an age.
/// </summary>
/// <param name="Amount">How much, in today's money.</param>
/// <param name="Age">The age.</param>
/// <param name="WithoutHome">Whether the home and its mortgages are left out.</param>
/// <param name="Chance">The chance of it in words, or why there's none.</param>
public sealed record ProjectedGoal(decimal Amount, int Age, bool WithoutHome, string Chance);
