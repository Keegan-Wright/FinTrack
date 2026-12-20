namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// A look back at a pay period, or a calendar month while pay isn't followed. What came in and went out, how budgets,
/// goals, debts and net worth did, bills that changed, the biggest spending and what's worth a look.
/// </summary>
public class MonthlyReview
{
    /// <summary>
    /// The month the period is named after, its first day.
    /// </summary>
    public DateOnly Month { get; init; }

    /// <summary>
    /// The period's first day.
    /// </summary>
    public DateOnly Start { get; init; }

    /// <summary>
    /// The period's last day.
    /// </summary>
    public DateOnly End { get; init; }

    /// <summary>
    /// Whether it runs from pay to pay rather than over a calendar month.
    /// </summary>
    public bool FromPayDay { get; init; }

    /// <summary>
    /// Whether the period is still going, so its figures are so far.
    /// </summary>
    public bool IsCurrent { get; init; }

    /// <summary>
    /// Whether there's a later period to go to.
    /// </summary>
    public bool HasNext { get; init; }

    /// <summary>
    /// The money in, income only, transfers between the user's accounts left out.
    /// </summary>
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// The money out, above 0, spending only, transfers between the user's accounts left out.
    /// </summary>
    public decimal MoneyOut { get; init; }

    /// <summary>
    /// The money in the period before.
    /// </summary>
    public decimal PreviousIn { get; init; }

    /// <summary>
    /// The money out the period before, above 0.
    /// </summary>
    public decimal PreviousOut { get; init; }

    /// <summary>
    /// The money in on average over the three periods before.
    /// </summary>
    public decimal AverageIn { get; init; }

    /// <summary>
    /// The money out on average over the three periods before, above 0.
    /// </summary>
    public decimal AverageOut { get; init; }

    /// <summary>
    /// The categories whose spending was well away from usual, biggest change first.
    /// </summary>
    public List<ReviewHighlight> WorthALook { get; init; } = [];

    /// <summary>
    /// Each budget and how it ended.
    /// </summary>
    public List<ReviewBudget> Budgets { get; init; } = [];

    /// <summary>
    /// What the budgets had left between them, less than 0 for over.
    /// </summary>
    public decimal BudgetsLeft { get; init; }

    /// <summary>
    /// The one-off budgets that ended and how each went over all of its days, the first to end first.
    /// </summary>
    public List<ReviewOneOffBudget> OneOffBudgets { get; init; } = [];

    /// <summary>
    /// Each savings goal and what went in.
    /// </summary>
    public List<ReviewGoal> Goals { get; init; } = [];

    /// <summary>
    /// Each debt and what was paid off it.
    /// </summary>
    public List<ReviewDebt> Debts { get; init; } = [];

    /// <summary>
    /// Net worth at the start, null when there's no history from then.
    /// </summary>
    public decimal? NetWorthStart { get; init; }

    /// <summary>
    /// Net worth at the end, or now while the period's going, null when there's none.
    /// </summary>
    public decimal? NetWorthEnd { get; init; }

    /// <summary>
    /// The bills that started, changed price or ended.
    /// </summary>
    public List<ReviewBillChange> Bills { get; init; } = [];

    /// <summary>
    /// The five biggest amounts spent, biggest first.
    /// </summary>
    public List<ReviewTransaction> Biggest { get; init; } = [];

    /// <summary>
    /// How much spending has no tag of the user's, null when most of it is untagged, so it doesn't nag someone who
    /// doesn't tag.
    /// </summary>
    public int? Untagged { get; init; }

    /// <summary>
    /// The payday allocation's lines for the period's payday, empty without one.
    /// </summary>
    public List<ReviewPaydayLine> Payday { get; init; } = [];
}
