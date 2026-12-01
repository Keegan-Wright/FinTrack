namespace FinanceTracker.Ai.Tools.SavingsGoals;

/// <summary>
/// What a savings goal had saved at the end of a day.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Saved">What was saved.</param>
/// <param name="IsApproximate">Whether it was worked out from transactions rather than given by the bank.</param>
public sealed record SavedInGoal(DateOnly Date, decimal Saved, bool IsApproximate);
