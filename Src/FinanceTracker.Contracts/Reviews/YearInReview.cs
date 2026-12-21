namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// A look back at a calendar year or UK tax year. What came in and went out each month, the biggest categories and
/// month, what subscriptions cost, net worth over the year, and the goals reached and debts cleared.
/// </summary>
public class YearInReview
{
    /// <summary>
    /// The year's first day.
    /// </summary>
    public DateOnly Start { get; init; }

    /// <summary>
    /// The year's last day.
    /// </summary>
    public DateOnly End { get; init; }

    /// <summary>
    /// Whether it's the tax year from 6 April rather than the calendar year.
    /// </summary>
    public bool IsTaxYear { get; init; }

    /// <summary>
    /// Whether the year is still going, so its figures are so far.
    /// </summary>
    public bool IsCurrent { get; init; }

    /// <summary>
    /// The money in.
    /// </summary>
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// The money out, above 0.
    /// </summary>
    public decimal MoneyOut { get; init; }

    /// <summary>
    /// Each month's money in and out, in order.
    /// </summary>
    public List<ReviewMonthTotal> Months { get; init; } = [];

    /// <summary>
    /// The categories most was spent on, most first.
    /// </summary>
    public List<ReviewCategory> BiggestCategories { get; init; } = [];

    /// <summary>
    /// The month most was spent in, null without spending.
    /// </summary>
    public DateOnly? BiggestMonth { get; init; }

    /// <summary>
    /// What was paid on subscriptions, bills paid by card or added by hand, in all.
    /// </summary>
    public decimal Subscriptions { get; init; }

    /// <summary>
    /// Net worth at the end of each month, in order, those without history left out.
    /// </summary>
    public List<ReviewNetWorthPoint> NetWorth { get; init; } = [];

    /// <summary>
    /// The names of the savings goals reached in the year.
    /// </summary>
    public List<string> GoalsReached { get; init; } = [];

    /// <summary>
    /// The names of the debts paid off in the year.
    /// </summary>
    public List<string> DebtsCleared { get; init; } = [];

    /// <summary>
    /// The one-off budgets that ended in the year and how each went, the first to end first.
    /// </summary>
    public List<ReviewOneOffBudget> OneOffBudgets { get; init; } = [];

    /// <summary>
    /// How what the user pays changed against the year before, null when the transactions don't go back that far.
    /// </summary>
    public ReviewInflation? Inflation { get; init; }

    /// <summary>
    /// What each asset the user sees cost to own in the year, the most first. Only those that cost anything.
    /// </summary>
    public List<ReviewAssetCost> AssetCosts { get; init; } = [];
}
