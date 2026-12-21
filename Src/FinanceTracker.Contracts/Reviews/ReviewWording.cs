using System.Globalization;

namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// What the monthly review says, the same on the page, in the PDF and when it's sent.
/// </summary>
public static class ReviewWording
{
    /// <summary>
    /// e.g. <c>Your October review</c>.
    /// </summary>
    /// <param name="month">The month the review is named after.</param>
    public static string Title(DateOnly month) =>
        $"Your {month.ToString("MMMM", CultureInfo.CurrentCulture)} review";

    /// <summary>
    /// The line a review is sent with. The month, then how far under or over budget it was and how net worth moved.
    /// </summary>
    /// <param name="review">The review.</param>
    public static string Headline(MonthlyReview review)
    {
        List<string> parts = [];

        if (review.Budgets.Count > 0)
        {
            parts.Add(BudgetsLeft(review.BudgetsLeft));
        }

        if (review.NetWorthStart is { } start && review.NetWorthEnd is { } end && start != end)
        {
            string direction = end > start ? "up" : "down";
            parts.Add($"net worth {direction} {Money(Math.Abs(end - start))}");
        }

        if (parts.Count == 0)
        {
            parts.Add($"{Money(review.MoneyIn)} in, {Money(review.MoneyOut)} out");
        }

        string month = review.Month.ToString("MMMM", CultureInfo.CurrentCulture);

        return $"{month}: {string.Join(", ", parts)}";
    }

    /// <summary>
    /// The line a review is sent with when amounts are kept out of notifications, e.g. on a lock screen.
    /// </summary>
    /// <param name="review">The review.</param>
    public static string HeadlineWithoutAmounts(MonthlyReview review) =>
        $"Your {review.Month.ToString("MMMM", CultureInfo.CurrentCulture)} review is ready";

    /// <summary>
    /// e.g. <c>Your 2026 in review</c> or <c>Your 2026 to 2027 tax year in review</c>.
    /// </summary>
    /// <param name="year">The year.</param>
    public static string YearTitle(YearInReview year) => $"Your {YearName(year)} in review";

    /// <summary>
    /// e.g. <c>2026</c> or <c>2026 to 2027 tax year</c>.
    /// </summary>
    /// <param name="year">The year.</param>
    public static string YearName(YearInReview year)
    {
        if (year.IsTaxYear)
        {
            return string.Create(CultureInfo.CurrentCulture, $"{year.Start.Year} to {year.End.Year} tax year");
        }

        return year.Start.Year.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// The line a year in review is sent with. The year, then the money in and out and any goals reached.
    /// </summary>
    /// <param name="year">The year.</param>
    public static string YearHeadline(YearInReview year)
    {
        List<string> parts = [$"{Money(year.MoneyIn)} in", $"{Money(year.MoneyOut)} out"];

        if (year.GoalsReached.Count == 1)
        {
            parts.Add("1 goal reached");
        }
        else if (year.GoalsReached.Count > 1)
        {
            parts.Add($"{year.GoalsReached.Count} goals reached");
        }

        return $"{YearName(year)}: {string.Join(", ", parts)}";
    }

    /// <summary>
    /// e.g. <c>£1,950.00 last month · £2,010.00 on average</c>, what a month's money in or out is compared with.
    /// </summary>
    /// <param name="previous">The month before.</param>
    /// <param name="average">The average over the three before.</param>
    public static string Compared(decimal previous, decimal average) =>
        $"{Money(previous)} last month · {Money(average)} on average";

    /// <summary>
    /// e.g. <c>Eating out £180.00, 38% above your 6 month average</c>.
    /// </summary>
    /// <param name="highlight">The category's spending against usual.</param>
    public static string Highlight(ReviewHighlight highlight)
    {
        string spent = $"{highlight.Category} {Money(highlight.ThisPeriod)}";

        if (highlight.ChangePercent is not { } percent)
        {
            return $"{spent}, not usually spent on";
        }

        string direction = percent > 0 ? "above" : "below";

        return $"{spent}, {Math.Abs(percent)}% {direction} your 6 month average";
    }

    /// <summary>
    /// e.g. <c>£214.00 under budget</c> or <c>£35.00 over budget</c>, what the budgets had left between them.
    /// </summary>
    /// <param name="left">What they had left, less than 0 for over.</param>
    public static string BudgetsLeft(decimal left)
    {
        if (left < 0)
        {
            return $"{Money(-left)} over budget";
        }

        return $"{Money(left)} under budget";
    }

    /// <summary>
    /// e.g. <c>£280.00 of £300.00 spent</c>.
    /// </summary>
    /// <param name="budget">The budget.</param>
    public static string BudgetSpent(ReviewBudget budget) =>
        $"{Money(budget.Spent)} of {Money(budget.Available)} spent";

    /// <summary>
    /// e.g. <c>£20.00 left</c> or <c>£15.00 over</c>.
    /// </summary>
    /// <param name="budget">The budget.</param>
    public static string BudgetLeft(ReviewBudget budget)
    {
        if (budget.Left < 0)
        {
            return $"{Money(-budget.Left)} over";
        }

        return $"{Money(budget.Left)} left";
    }

    /// <summary>
    /// e.g. <c>£1,420.00 of £1,500.00 spent</c>.
    /// </summary>
    /// <param name="budget">The one-off budget.</param>
    public static string OneOffSpent(ReviewOneOffBudget budget) =>
        $"{Money(budget.Spent)} of {Money(budget.Total)} spent";

    /// <summary>
    /// e.g. <c>£80.00 under</c>, <c>£30.00 over</c> or <c>On budget</c>.
    /// </summary>
    /// <param name="budget">The one-off budget.</param>
    public static string OneOffLeft(ReviewOneOffBudget budget)
    {
        if (budget.Left < 0)
        {
            return $"{Money(-budget.Left)} over";
        }

        return budget.Left == 0 ? "On budget" : $"{Money(budget.Left)} under";
    }

    /// <summary>
    /// e.g. <c>£150.00 in · £1,275.50 of £2,500.00 saved</c>.
    /// </summary>
    /// <param name="goal">The goal.</param>
    public static string Goal(ReviewGoal goal)
    {
        string saved = $"{Money(goal.Saved)} of {Money(goal.Target)} saved";

        if (goal.PutIn < 0)
        {
            return $"{Money(-goal.PutIn)} out · {saved}";
        }

        return $"{Money(goal.PutIn)} in · {saved}";
    }

    /// <summary>
    /// e.g. <c>£250.00 paid off · £7,750.00 left</c>.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string Debt(ReviewDebt debt) => $"{Money(debt.Paid)} paid off · {Money(debt.Owed)} left";

    /// <summary>
    /// e.g. <c>Up £1,050.00 since the start</c>, null without net worth from both ends.
    /// </summary>
    /// <param name="start">Net worth at the start.</param>
    /// <param name="end">Net worth at the end.</param>
    public static string? NetWorthChange(decimal? start, decimal? end)
    {
        if (start is not { } from || end is not { } to)
        {
            return null;
        }

        decimal change = to - from;

        if (change == 0)
        {
            return "No change since the start";
        }

        string direction = change > 0 ? "Up" : "Down";

        return $"{direction} {Money(Math.Abs(change))} since the start";
    }

    /// <summary>
    /// e.g. <c>Went up from £10.99 to £12.99 on 8 Mar</c>, <c>Started on 2 Mar, £30.00</c> or <c>Ended on 20 Mar</c>.
    /// </summary>
    /// <param name="change">The bill's change.</param>
    public static string BillChange(ReviewBillChange change)
    {
        string on = change.On.ToString("d MMM", CultureInfo.CurrentCulture);

        switch (change.Kind)
        {
            case ReviewBillChangeKind.Started:
                return $"Started on {on}, {Money(change.Amount)}";
            case ReviewBillChangeKind.Ended:
                return $"Ended on {on}";
            default:
                return PriceChange(change.From ?? 0, change.Amount, on);
        }
    }

    /// <summary>
    /// e.g. <c>12 transactions this month have no tag</c>.
    /// </summary>
    /// <param name="untagged">How many.</param>
    public static string Untagged(int untagged)
    {
        if (untagged == 1)
        {
            return "1 transaction this month has no tag";
        }

        return $"{untagged} transactions this month have no tag";
    }

    /// <summary>
    /// e.g. <c>Up from £10.99 to £12.99 on 8 Mar</c>.
    /// </summary>
    private static string PriceChange(decimal from, decimal to, string on)
    {
        string direction = to > from ? "Went up" : "Went down";

        return $"{direction} from {Money(from)} to {Money(to)} on {on}";
    }

    /// <summary>
    /// An amount in the user's currency, as the app shows it.
    /// </summary>
    /// <param name="amount">The amount.</param>
    public static string Money(decimal amount) => amount.ToString("C", CultureInfo.CurrentCulture);
}
