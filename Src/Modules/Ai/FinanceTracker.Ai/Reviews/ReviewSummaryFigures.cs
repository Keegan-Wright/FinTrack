using System.Globalization;
using System.Text.Json.Nodes;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Ai.Reviews;

/// <summary>
/// The figures a model is given to summarise a review. Totals and names the user gave their budgets, goals, debts,
/// bills and assets only. No transactions, descriptions or accounts.
/// </summary>
public static class ReviewSummaryFigures
{
    /// <summary>
    /// A monthly review's figures.
    /// </summary>
    /// <param name="review">The review.</param>
    public static JsonObject Of(MonthlyReview review)
    {
        ArgumentNullException.ThrowIfNull(review);

        JsonObject figures = new()
        {
            ["period"] = review.Month.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            ["from"] = Day(review.Start),
            ["to"] = Day(review.End),
            ["notOverYet"] = review.IsCurrent,
            ["moneyIn"] = review.MoneyIn,
            ["moneyOut"] = review.MoneyOut,
            ["moneyInMonthBefore"] = review.PreviousIn,
            ["moneyOutMonthBefore"] = review.PreviousOut,
            ["moneyInAverageOf3MonthsBefore"] = review.AverageIn,
            ["moneyOutAverageOf3MonthsBefore"] = review.AverageOut,
            ["spendingAwayFromUsual"] = new JsonArray([.. review.WorthALook.Select(Highlight)]),
            ["budgets"] = new JsonArray([.. review.Budgets.Select(Budget)]),
            ["oneOffBudgetsEnded"] = new JsonArray([.. review.OneOffBudgets.Select(OneOffBudget)]),
            ["savingsGoals"] = new JsonArray([.. review.Goals.Select(Goal)]),
            ["debts"] = new JsonArray([.. review.Debts.Select(Debt)]),
            ["billChanges"] = new JsonArray([.. review.Bills.Select(BillChange)])
        };

        if (review.NetWorthStart is { } start && review.NetWorthEnd is { } end)
        {
            figures["netWorthAtStart"] = start;
            figures["netWorthAtEnd"] = end;
        }

        if (review.Untagged is { } untagged)
        {
            figures["untaggedTransactions"] = untagged;
        }

        return figures;
    }

    /// <summary>
    /// A year in review's figures.
    /// </summary>
    /// <param name="year">The year.</param>
    public static JsonObject Of(YearInReview year)
    {
        ArgumentNullException.ThrowIfNull(year);

        JsonObject figures = new()
        {
            ["period"] = year.IsTaxYear ? "UK tax year" : "Calendar year",
            ["from"] = Day(year.Start),
            ["to"] = Day(year.End),
            ["notOverYet"] = year.IsCurrent,
            ["moneyIn"] = year.MoneyIn,
            ["moneyOut"] = year.MoneyOut,
            ["months"] = new JsonArray([.. year.Months.Select(Month)]),
            ["biggestCategories"] = new JsonArray([.. year.BiggestCategories.Select(Category)]),
            ["subscriptions"] = year.Subscriptions,
            ["netWorthByMonthEnd"] = new JsonArray([.. year.NetWorth.Select(NetWorth)]),
            ["savingsGoalsReached"] = new JsonArray([.. year.GoalsReached.Select(static x => JsonValue.Create(x))]),
            ["debtsPaidOff"] = new JsonArray([.. year.DebtsCleared.Select(static x => JsonValue.Create(x))]),
            ["oneOffBudgetsEnded"] = new JsonArray([.. year.OneOffBudgets.Select(OneOffBudget)]),
            ["assetRunningCosts"] = new JsonArray([.. year.AssetCosts.Select(AssetCost)])
        };

        if (year.Inflation?.BillsPercent is { } bills)
        {
            figures["billsCostPercentMoreThanTheYearBefore"] = bills;
        }

        if (year.Inflation?.PlacesPercent is { } places)
        {
            figures["usualPlacesCostPercentMoreAVisitThanTheYearBefore"] = places;
        }

        return figures;
    }

    private static JsonNode Highlight(ReviewHighlight highlight) => new JsonObject
    {
        ["category"] = highlight.Category,
        ["spent"] = highlight.ThisPeriod,
        ["sixMonthAverage"] = highlight.Average
    };

    private static JsonNode Budget(ReviewBudget budget) => new JsonObject
    {
        ["name"] = budget.Name, ["available"] = budget.Available, ["spent"] = budget.Spent
    };

    private static JsonNode OneOffBudget(ReviewOneOffBudget budget) => new JsonObject
    {
        ["name"] = budget.Name,
        ["from"] = Day(budget.StartsOn),
        ["to"] = Day(budget.EndsOn),
        ["total"] = budget.Total,
        ["spentOverAllOfIt"] = budget.Spent,
        ["left"] = budget.Left
    };

    private static JsonNode AssetCost(ReviewAssetCost asset) => new JsonObject
    {
        ["asset"] = asset.Name, ["costToOwn"] = asset.Total
    };

    private static JsonNode Goal(ReviewGoal goal) => new JsonObject
    {
        ["name"] = goal.Name,
        ["putIn"] = goal.PutIn,
        ["saved"] = goal.Saved,
        ["target"] = goal.Target,
        ["reachedThisMonth"] = goal.Reached
    };

    private static JsonNode Debt(ReviewDebt debt) => new JsonObject
    {
        ["name"] = debt.Name, ["paidThisMonth"] = debt.Paid, ["stillOwed"] = debt.Owed
    };

    private static JsonNode BillChange(ReviewBillChange change)
    {
        JsonObject node = new()
        {
            ["name"] = change.Name, ["change"] = change.Kind.ToString(), ["amount"] = change.Amount
        };

        if (change.From is { } from)
        {
            node["previousAmount"] = from;
        }

        return node;
    }

    private static JsonNode Month(ReviewMonthTotal month) => new JsonObject
    {
        ["month"] = month.Month.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
        ["moneyIn"] = month.MoneyIn,
        ["moneyOut"] = month.MoneyOut
    };

    private static JsonNode Category(ReviewCategory category) => new JsonObject
    {
        ["category"] = category.Category, ["spent"] = category.Spent
    };

    private static JsonNode NetWorth(ReviewNetWorthPoint point) => new JsonObject
    {
        ["date"] = Day(point.Date), ["netWorth"] = point.NetWorth
    };

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
