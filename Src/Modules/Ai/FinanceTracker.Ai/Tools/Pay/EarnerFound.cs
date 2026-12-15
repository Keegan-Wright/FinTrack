namespace FinanceTracker.Ai.Tools.Pay;

/// <summary>
/// One person's part of the household income.
/// </summary>
/// <param name="Name">Their name, or "You" for the user.</param>
/// <param name="Monthly">What they take home a month, 0 when it isn't known.</param>
/// <param name="From">Where it comes from. Their pay as found in transactions, the monthly income given on the
/// Household page, or not known.</param>
public sealed record EarnerFound(string Name, decimal Monthly, string From);
