namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// Days whose transactions budgets need, both ends included.
/// </summary>
/// <param name="Start">The first day.</param>
/// <param name="End">The last day.</param>
internal sealed record DaysToLoad(DateOnly Start, DateOnly End);
