namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// What the user spent on a day.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Spent">What was spent.</param>
/// <param name="Payments">How many payments.</param>
public sealed record DaySpent(DateOnly Date, decimal Spent, int Payments);
