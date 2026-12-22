using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Asset = FinanceTracker.Domain.Assets.Asset;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reviews;

public class ReviewServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 11, 3, 8, 0, 0, DateTimeKind.Utc);

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly IReportService _reportService = Substitute.For<IReportService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly IBillsService _billsService = Substitute.For<IBillsService>();

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username));

        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview());

        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns([]);

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SpentInTimePeriodReport>());

        _reportService.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SpentInCategoryReport>());

        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Transaction>());

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());

        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthHistory());

        _reportService.GetInflationAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new InflationReport { From = Month(1), To = Month(11) });
    }

    [Test]
    public async Task GetMonth_MoneyInAndOut_ComparesWithTheMonthBeforeAndTheAverageOfThree()
    {
        // Arrange
        ReportsMoney(
            (Month(10), 2400m, -2100m), (Month(9), 2400m, -1950m), (Month(8), 2300m, -2000m),
            (Month(7), 2500m, -2080m));

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.Start).IsEqualTo(Month(10));
            await Assert.That(review.End).IsEqualTo(new DateOnly(2026, 10, 31));
            await Assert.That(review.IsCurrent).IsFalse();
            await Assert.That(review.MoneyIn).IsEqualTo(2400m);
            await Assert.That(review.MoneyOut).IsEqualTo(2100m);
            await Assert.That(review.PreviousOut).IsEqualTo(1950m);
            await Assert.That(review.AverageIn).IsEqualTo(2400m);
            await Assert.That(review.AverageOut).IsEqualTo(2010m);
        }
    }

    [Test]
    public async Task GetMonth_OneOffBudgets_AreThoseThatEndedInIt()
    {
        // Arrange
        HasOneOffs();

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert, its whole spending though it started the month before
        ReviewOneOffBudget trip = review.OneOffBudgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That(trip.Name).IsEqualTo("October trip");
            await Assert.That(trip.Spent).IsEqualTo(420m);
            await Assert.That(trip.Left).IsEqualTo(80m);
            await Assert.That(review.BudgetsLeft).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetYear_OneOffBudgets_AreThoseThatEndedInItInOrder()
    {
        // Arrange
        HasOneOffs();

        // Act
        YearInReview year = await Subject().GetYearAsync(2026, taxYear: false, CancellationToken);

        // Assert
        await Assert.That(year.OneOffBudgets.Select(static x => x.Name)).IsEquivalentTo(["March trip", "October trip"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetMonth_CategoryWellAboveItsAverage_IsWorthALook()
    {
        // Arrange
        List<SpentInCategoryReport> categories =
        [
            Category("Eating out", (Month(10), -180m), (Month(9), -130m), (Month(8), -130m), (Month(7), -130m),
                (Month(6), -130m), (Month(5), -130m), (Month(4), -130m)),
            Category("Groceries", (Month(10), -300m), (Month(9), -300m), (Month(8), -310m), (Month(7), -290m),
                (Month(6), -300m), (Month(5), -300m), (Month(4), -300m))
        ];

        _reportService.GetCategoryBreakdownReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => categories.ToAsyncEnumerable());

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        await Assert.That(review.WorthALook.Select(static x => (x.Category, x.ThisPeriod, x.Average, x.ChangePercent)))
            .IsEquivalentTo([("Eating out", 180m, 130m, (int?)38)]);
    }

    [Test]
    public async Task GetMonth_Spending_ListsTheBiggestLeavingOutMovesBetweenAccounts()
    {
        // Arrange
        ReturnsTransactions(
            Spent("Sample Garage", -320m, ["Car"]), Spent("Sample Grocer", -80m, ["Groceries"]),
            Spent("Sample Cafe", -12m, []), Spent("To savings", -500m, [], countsAsSpending: false),
            Spent("Wages", 2400m, []));

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.Biggest.Select(static x => (x.Description, x.Amount))).IsEquivalentTo(
                [("Sample Garage", 320m), ("Sample Grocer", 80m), ("Sample Cafe", 12m)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(review.Untagged).IsEqualTo(1);
        }
    }

    [Test]
    public async Task GetMonth_MostSpendingUntagged_LeavesTheUntaggedCountOut()
    {
        // Arrange
        ReturnsTransactions(Spent("Sample Garage", -320m, ["Car"]), Spent("Sample Cafe", -12m, []));

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        await Assert.That(review.Untagged).IsNull();
    }

    [Test]
    public async Task GetMonth_Budgets_LeavesOutThoseCoveringNothingAndAddsUpWhatWasLeft()
    {
        // Arrange
        _budgetsService.GetMonthAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(new BudgetMonthOverview
        {
            Budgets =
            [
                new BudgetStatus { BudgetId = Guid.NewGuid(), Name = "Groceries", Available = 300m, Spent = 280m },
                new BudgetStatus { BudgetId = Guid.NewGuid(), Name = "Fun", Available = 100m, Spent = 135m },
                new BudgetStatus { BudgetId = Guid.NewGuid(), Name = "Old", Available = 50m, CoversNothing = true }
            ]
        });

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.Budgets.Select(static x => (x.Name, x.Left)))
                .IsEquivalentTo([("Groceries", 20m), ("Fun", -35m)]);

            await Assert.That(review.BudgetsLeft).IsEqualTo(-15m);
        }
    }

    [Test]
    public async Task GetMonth_GoalPassingItsTarget_SaysWhatWentInAndThatItWasReached()
    {
        // Arrange
        Guid goalId = Guid.NewGuid();

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            new[] { new SavingsGoal { Id = goalId, Name = "Holiday", Saved = 1300m, Target = 1200m } }
                .ToAsyncEnumerable());

        _savingsGoalsService.GetSavingsGoalHistoryAsync(goalId, Arg.Any<CancellationToken>()).Returns(
        [
            new BalancePoint { Date = new DateOnly(2026, 9, 30), Amount = 1125.5m },
            new BalancePoint { Date = new DateOnly(2026, 10, 31), Amount = 1275.5m },
            new BalancePoint { Date = new DateOnly(2026, 11, 2), Amount = 1300m }
        ]);

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        await Assert.That(review.Goals.Select(static x => (x.Name, x.PutIn, x.Saved, x.Reached)))
            .IsEquivalentTo([("Holiday", 150m, 1275.5m, true)]);
    }

    [Test]
    public async Task GetMonth_Debts_AddsUpPaymentsInTheMonthLeavingOutOnesPaidOffBefore()
    {
        // Arrange
        Debt loan = Debt("Car loan", owed: 7750m);
        Debt cleared = Debt("Old card", owed: 0m);

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { loan, cleared }.ToAsyncEnumerable());

        _debtsService.GetDebtAsync(loan.Id, Arg.Any<CancellationToken>()).Returns(new DebtDetail
        {
            Debt = loan,
            Payments = [Payment(250m, new DateTime(2026, 10, 15, 9, 0, 0, DateTimeKind.Utc)),
                Payment(250m, new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc))]
        });

        _debtsService.GetDebtAsync(cleared.Id, Arg.Any<CancellationToken>()).Returns(new DebtDetail
        {
            Debt = cleared, Payments = [Payment(90m, new DateTime(2026, 6, 15, 9, 0, 0, DateTimeKind.Utc))]
        });

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        await Assert.That(review.Debts.Select(static x => (x.Name, x.Paid, x.Owed)))
            .IsEquivalentTo([("Car loan", 250m, 7750m)]);
    }

    [Test]
    public async Task GetMonth_Bills_ListsThoseThatStartedChangedOrEndedInTheMonthInOrder()
    {
        // Arrange
        Bill streaming = Bill("Streaming", startsOn: new DateOnly(2025, 1, 8),
            priceChanges: [new BillPriceChange { On = new DateOnly(2026, 10, 8), From = 10.99m, To = 12.99m }]);

        Bill gym = Bill("Gym", startsOn: new DateOnly(2026, 10, 2));
        Bill phone = Bill("Phone", startsOn: new DateOnly(2024, 3, 1), endedOn: new DateOnly(2026, 10, 20));
        Bill water = Bill("Water", startsOn: new DateOnly(2026, 9, 1));

        _billsService.GetBillsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { streaming, gym, phone, water }.ToAsyncEnumerable());

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        await Assert.That(review.Bills.Select(static x => (x.Name, x.Kind, x.From))).IsEquivalentTo(
            [("Gym", ReviewBillChangeKind.Started, (decimal?)null),
                ("Streaming", ReviewBillChangeKind.PriceChanged, 10.99m),
                ("Phone", ReviewBillChangeKind.Ended, (decimal?)null)],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetMonth_NetWorth_TakesTheDayBeforeTheStartAndTheLastDay()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(
            new NetWorthHistory
            {
                Points =
                [
                    new NetWorthPoint { Date = new DateOnly(2026, 9, 30), NetWorth = 10000m },
                    new NetWorthPoint { Date = new DateOnly(2026, 10, 31), NetWorth = 11050m }
                ]
            });

        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 10, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.NetWorthStart).IsEqualTo(10000m);
            await Assert.That(review.NetWorthEnd).IsEqualTo(11050m);
        }
    }

    [Test]
    public async Task GetMonth_ThisMonth_IsCurrentWithNothingAfterIt()
    {
        // Act
        MonthlyReview review = await Subject().GetMonthAsync(2026, 11, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(review.IsCurrent).IsTrue();
            await Assert.That(review.HasNext).IsFalse();
        }
    }

    [Test]
    public async Task GetYear_SoFar_TotalsEachMonthUpToThisOneAndFindsTheBiggest()
    {
        // Arrange
        SpentInTimePeriodReport report = new()
        {
            YearlyBreakdown =
            [
                new SpentInTimePeriodReportYearlyBreakdown
                {
                    Year = 2026,
                    MonthlyBreakdown =
                    [
                        new SpentInTimePeriodReportMonthlyBreakdown
                        {
                            MonthNumber = 3,
                            DailyBreakdown =
                            [
                                new SpentInTimePeriodReportDailyBreakdown
                                {
                                    Date = new DateOnly(2026, 3, 2), TotalIn = 2400m, TotalOut = -900m
                                },
                                new SpentInTimePeriodReportDailyBreakdown
                                {
                                    Date = new DateOnly(2026, 3, 20), TotalOut = -2000m
                                }
                            ]
                        },
                        new SpentInTimePeriodReportMonthlyBreakdown
                        {
                            MonthNumber = 4,
                            DailyBreakdown =
                            [
                                new SpentInTimePeriodReportDailyBreakdown
                                {
                                    Date = new DateOnly(2026, 4, 2), TotalIn = 2400m, TotalOut = -1500m
                                }
                            ]
                        }
                    ]
                }
            ]
        };

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[] { report }.ToAsyncEnumerable());

        // Act
        YearInReview year = await Subject().GetYearAsync(2026, taxYear: false, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsCurrent).IsTrue();
            await Assert.That(year.Months.Count).IsEqualTo(11);
            await Assert.That(year.MoneyIn).IsEqualTo(4800m);
            await Assert.That(year.MoneyOut).IsEqualTo(4400m);
            await Assert.That(year.BiggestMonth).IsEqualTo(Month(3));
        }
    }

    [Test]
    public async Task GetYear_Inflation_IsBillsAndPlacesAgainstTheYearBefore()
    {
        // Arrange
        _reportService.GetInflationAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new InflationReport
            {
                From = Month(1),
                To = Month(11),
                EarlierFrom = Month(1).AddYears(-1),
                EarlierTo = Month(11).AddYears(-1),
                Bills = new InflationFigure { Before = 1000m, Now = 1042m }
            });

        // Act
        YearInReview year = await Subject().GetYearAsync(2026, taxYear: false, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.Inflation!.BillsPercent).IsEqualTo(4.2m);
            await Assert.That(year.Inflation!.PlacesPercent).IsNull();
        }
    }

    [Test]
    public async Task GetYear_NoYearToCompareWith_HasNoInflation()
    {
        // Act
        YearInReview year = await Subject().GetYearAsync(2026, taxYear: false, CancellationToken);

        // Assert
        await Assert.That(year.Inflation).IsNull();
    }

    [Test]
    public async Task GetYear_AssetCosts_AreThoseInTheYear()
    {
        // Arrange
        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("fuel", "main", Paid(-60m, 2026, 3)))
            .Do(s => s.TransactionScenario.WithTransaction("repair", "main", Paid(-400m, 2026, 9)))
            .Do(s => s.TransactionScenario.WithTransaction("last-year", "main", Paid(-300m, 2025, 12)));

        Guid carId;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Asset car = new(Scenario.UserMappings[Username], "Car", AssetKind.Vehicle, 8_000m,
                new DateOnly(2025, 1, 1), null);

            context.Assets.Add(car);
            List<BankTransaction> transactions = await context.BankTransactions.ToListAsync(CancellationToken);

            foreach (BankTransaction transaction in transactions)
            {
                transaction.PayIntoAsset(car, transaction.UserId, Now, kind: AssetLinkKind.Cost);
            }

            await context.SaveChangesAsync(CancellationToken);
            carId = car.Id;
        }

        // Act
        YearInReview year = await Subject().GetYearAsync(2026, taxYear: false, CancellationToken);

        // Assert
        await Assert.That(year.AssetCosts.Select(static x => (x.AssetId, x.Name, x.Total)))
            .IsEquivalentTo([(carId, "Car", 460m)]);
    }

    [Test]
    public async Task GetYear_TaxYear_RunsFrom6April()
    {
        // Act
        YearInReview year = await Subject().GetYearAsync(2025, taxYear: true, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.Start).IsEqualTo(new DateOnly(2025, 4, 6));
            await Assert.That(year.End).IsEqualTo(new DateOnly(2026, 4, 5));
            await Assert.That(year.IsCurrent).IsFalse();
        }
    }

    private static DateOnly Month(int month) => new(2026, month, 1);

    private void ReportsMoney(params (DateOnly Start, decimal In, decimal Out)[] months)
    {
        SpentInTimePeriodReport report = new()
        {
            YearlyBreakdown =
            [
                new SpentInTimePeriodReportYearlyBreakdown
                {
                    Year = 2026,
                    MonthlyBreakdown =
                    [
                        .. months.Select(static x => new SpentInTimePeriodReportMonthlyBreakdown
                        {
                            MonthNumber = x.Start.Month, Start = x.Start, End = x.Start.AddMonths(1).AddDays(-1),
                            TotalIn = x.In, TotalOut = x.Out
                        })
                    ]
                }
            ]
        };

        _reportService.GetSpentInTimePeriodReportAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[] { report }.ToAsyncEnumerable());
    }

    /// <summary>
    /// Trips that ended in October, March and the year before, with one still running.
    /// </summary>
    private void HasOneOffs() =>
        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns(
        [
            OneOff("Running", OneOffBudgetState.Running, new DateOnly(2026, 10, 28), new DateOnly(2026, 11, 10)),
            OneOff("October trip", OneOffBudgetState.Ended, new DateOnly(2026, 9, 26), new DateOnly(2026, 10, 3)),
            OneOff("March trip", OneOffBudgetState.Ended, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 8)),
            OneOff("Last year", OneOffBudgetState.Ended, new DateOnly(2025, 7, 1), new DateOnly(2025, 7, 8))
        ]);

    private static OneOffBudgetStatus OneOff(string name, OneOffBudgetState state, DateOnly startsOn,
        DateOnly endsOn) => new()
    {
        BudgetId = Guid.NewGuid(), Name = name, State = state, StartsOn = startsOn, EndsOn = endsOn, Total = 500m,
        Spent = 420m, Remaining = 80m
    };

    private static SpentInCategoryReport Category(string name, params (DateOnly Start, decimal Out)[] months) => new()
    {
        Category = name,
        YearlyBreakdown =
        [
            new SpentInCategoryReportYearlyBreakdown
            {
                Year = 2026,
                MonthlyBreakdown =
                [
                    .. months.Select(static x => new SpentInCategoryReportMonthlyBreakdown
                    {
                        MonthNumber = x.Start.Month, Start = x.Start, TotalOut = x.Out
                    })
                ]
            }
        ]
    };

    private void ReturnsTransactions(params Transaction[] transactions) =>
        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => transactions.ToAsyncEnumerable());

    private static Transaction Spent(string description, decimal amount, List<string> tags,
        bool countsAsSpending = true) => new()
    {
        TransactionId = Guid.NewGuid(),
        Description = description,
        TransactionType = "DEBIT",
        TransactionCategory = "PURCHASE",
        Amount = amount,
        Currency = "GBP",
        TransactionTime = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Utc),
        Pending = false,
        Tags = tags,
        CustomTags = tags,
        CountsAsIncomeOrSpending = countsAsSpending
    };

    private static Debt Debt(string name, decimal owed) => new()
    {
        Id = Guid.NewGuid(), Name = name, Owed = owed, Forecast = new DebtForecast()
    };

    private static DebtPaymentItem Payment(decimal amount, DateTime paidAt) => new()
    {
        Description = "Payment", AccountName = "Current account", Amount = amount, PaidAt = paidAt
    };

    private static Bill Bill(string name, DateOnly startsOn, List<BillPriceChange>? priceChanges = null,
        DateOnly? endedOn = null) => new()
    {
        Id = Guid.NewGuid(), Name = name, Payee = name, AccountName = "Current account", StartsOn = startsOn,
        EndedOn = endedOn, ExpectedAmount = 30m, PriceChanges = priceChanges ?? []
    };

    private static TransactionDetails Paid(decimal amount, int year, int month) =>
        new(Guid.NewGuid().ToString(), "CAR CO", TransactionType.Debit, "PURCHASE", amount, "GBP",
            new DateTime(year, month, 10, 12, 0, 0, DateTimeKind.Utc), false, [], TransactionMetadata.None, false);

    private ReviewService Subject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<ReviewService>.Instance, new FixedTimeProvider(Now),
            _budgetsService, _reportService, _transactionsService, _savingsGoalsService, _debtsService,
            _netWorthService, _billsService);
}
