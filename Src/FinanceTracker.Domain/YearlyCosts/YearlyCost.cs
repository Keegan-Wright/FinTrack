namespace FinanceTracker.Domain.YearlyCosts;

/// <summary>
/// A cost that comes round less often than monthly, and what to put aside each month to have it by then.
/// </summary>
/// <param name="Source">Where it comes from.</param>
/// <param name="SourceId">The bill or calendar event it comes from.</param>
/// <param name="Name">What it's called.</param>
/// <param name="Amount">What it next costs.</param>
/// <param name="NextOn">When it's next due.</param>
/// <param name="TimesAYear">How many times a year it comes round, 4 for quarterly, 1 for yearly.</param>
/// <param name="SavingsGoalId">The savings goal saving for it, null for none.</param>
/// <param name="Saved">What its goal has saved, 0 without one.</param>
/// <param name="SetAsidePerMonth">What to put aside a month to have it by <paramref name="NextOn"/>, see
/// <see cref="YearlyCostCalculator.SetAside"/>.</param>
public sealed record YearlyCost(
    YearlyCostSource Source,
    Guid SourceId,
    string Name,
    decimal Amount,
    DateOnly NextOn,
    int TimesAYear,
    Guid? SavingsGoalId,
    decimal Saved,
    decimal SetAsidePerMonth);
