namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// What a budget spent in a finished month, as it's cached.
/// </summary>
/// <param name="BudgetId">The budget.</param>
/// <param name="Year">The month's year.</param>
/// <param name="Month">The month, 1 to 12.</param>
/// <param name="Spent">What it spent, see <see cref="Domain.Budgeting.BudgetCalculator.SpentByMonth"/>.</param>
internal sealed record PastBudgetMonth(Guid BudgetId, int Year, int Month, decimal Spent);
