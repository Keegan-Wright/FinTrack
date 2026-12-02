namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// What a debt owed on a day.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Owed">What was owed.</param>
public sealed record DebtOwed(DateOnly Date, decimal Owed);
