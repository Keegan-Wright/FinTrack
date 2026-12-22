using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reviews;

/// <summary>
/// Reviews with a bit of everything, made up for the tests.
/// </summary>
internal static class ReviewSamples
{
    /// <summary>
    /// October 2026's review, a calendar month.
    /// </summary>
    public static MonthlyReview October() => new()
    {
        Month = new DateOnly(2026, 10, 1),
        Start = new DateOnly(2026, 10, 1),
        End = new DateOnly(2026, 10, 31),
        MoneyIn = 2400m,
        MoneyOut = 2100m,
        PreviousIn = 2400m,
        PreviousOut = 1950m,
        AverageIn = 2400m,
        AverageOut = 2010m,
        WorthALook =
            [new ReviewHighlight { Category = "Eating out", ThisPeriod = 180m, Average = 130m, ChangePercent = 38 }],
        Budgets =
        [
            new ReviewBudget { BudgetId = Guid.NewGuid(), Name = "Groceries", Available = 300m, Spent = 280m,
                Left = 20m }
        ],
        BudgetsLeft = 20m,
        OneOffBudgets =
        [
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Trip to Spain", StartsOn = new DateOnly(2026, 9, 26),
                EndsOn = new DateOnly(2026, 10, 9), Total = 1500m, Spent = 1420m, Left = 80m
            },
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Garden", StartsOn = new DateOnly(2026, 9, 1),
                EndsOn = new DateOnly(2026, 10, 20), Total = 600m, Spent = 645.5m, Left = -45.5m
            }
        ],
        Goals =
        [
            new ReviewGoal
            {
                SavingsGoalId = Guid.NewGuid(), Name = "Holiday", PutIn = 150m, Saved = 1275.5m, Target = 2500m
            }
        ],
        Debts = [new ReviewDebt { DebtId = Guid.NewGuid(), Name = "Car loan", Paid = 250m, Owed = 7750m }],
        NetWorthStart = 10000m,
        NetWorthEnd = 11050m,
        Bills =
        [
            new ReviewBillChange
            {
                BillId = Guid.NewGuid(), Name = "Streaming", Kind = ReviewBillChangeKind.PriceChanged,
                On = new DateOnly(2026, 10, 8), From = 10.99m, Amount = 12.99m
            }
        ],
        Biggest =
        [
            new ReviewTransaction
            {
                TransactionId = Guid.NewGuid(), Description = "Sample Garage", Amount = 320m,
                On = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Utc), AccountName = "Current account"
            }
        ],
        Untagged = 4,
        Payday =
        [
            new ReviewPaydayLine
            {
                Kind = AllocationLineKind.SavingsGoal, Name = "Holiday", Given = 150m,
                Progress = AllocationLineProgress.Seen
            }
        ]
    };

    /// <summary>
    /// 2026's year in review, a calendar year.
    /// </summary>
    public static YearInReview Year2026() => new()
    {
        Start = new DateOnly(2026, 1, 1),
        End = new DateOnly(2026, 12, 31),
        MoneyIn = 28800m,
        MoneyOut = 25200m,
        Months = [new ReviewMonthTotal { Month = new DateOnly(2026, 1, 1), MoneyIn = 2400m, MoneyOut = 2100m }],
        BiggestCategories = [new ReviewCategory { Category = "Groceries", Spent = 3600m }],
        BiggestMonth = new DateOnly(2026, 1, 1),
        Subscriptions = 420m,
        GoalsReached = ["Holiday"],
        DebtsCleared = ["Credit card"],
        Inflation = new ReviewInflation { BillsPercent = 4.2m, PlacesPercent = -1m },
        AssetCosts = [new ReviewAssetCost { AssetId = Guid.NewGuid(), Name = "Car", Total = 1_240m }],
        OneOffBudgets =
        [
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Trip to Spain", StartsOn = new DateOnly(2026, 9, 26),
                EndsOn = new DateOnly(2026, 10, 9), Total = 1500m, Spent = 1420m, Left = 80m
            },
            new ReviewOneOffBudget
            {
                BudgetId = Guid.NewGuid(), Name = "Garden", StartsOn = new DateOnly(2026, 9, 1),
                EndsOn = new DateOnly(2026, 10, 20), Total = 600m, Spent = 645.5m, Left = -45.5m
            }
        ]
    };
}
