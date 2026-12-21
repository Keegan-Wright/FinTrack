using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reports;

/// <summary>
/// Trends and comparisons, with today in July 2025, so June is the month just ended.
/// </summary>
public class CategoryTrendsTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetCategoryTrendsAsync_NoDates_RunsFromTheFirstTransactionToTheMonthJustEnded()
    {
        // Arrange, July's is in the month still going
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("march", "main", Spend(-10m, 2025, 3, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend(-20m, 2025, 6, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("july", "main", Spend(-99m, 2025, 7, "Groceries")));

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(new TrendCategories(),
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Select(static x => (x.Year, x.MonthNumber)))
                .IsEquivalentTo([(2025, 3), (2025, 4), (2025, 5), (2025, 6)],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(report.Categories.Single().Spent).IsEquivalentTo([10m, 0m, 0m, 20m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetCategoryTrendsAsync_WithDates_ShowsOnlyTheirMonths_AndAveragesOnlyWithinThem()
    {
        // Arrange, December's is before the dates so isn't in February's average
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("december", "main", Spend(-500m, 2024, 12, "Fun")))
            .Do(s => s.TransactionScenario.WithTransaction("january", "main", Spend(-30m, 2025, 1, "Fun")))
            .Do(s => s.TransactionScenario.WithTransaction("february", "main", Spend(-60m, 2025, 2, "Fun")))
            .Do(s => s.TransactionScenario.WithTransaction("april", "main", Spend(-500m, 2025, 4, "Fun")));

        TrendCategories januaryToMarch = new()
        {
            Filters = new FilterTransactions
            {
                FromDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ToDate = new DateTime(2025, 3, 31, 23, 59, 59, DateTimeKind.Utc)
            },
            AverageMonths = 6
        };

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(januaryToMarch, CancellationToken);

        // Assert, March against January and February, 45 on average
        CategoryTrendLine fun = report.Categories.Single();

        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Select(static x => x.MonthNumber)).IsEquivalentTo([1, 2, 3],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(fun.Average).IsEquivalentTo(new decimal?[] { null, 30m, 45m },
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(fun.Change).IsEqualTo(-45m);
            await Assert.That(fun.ChangePercent).IsEqualTo(-100);
        }
    }

    [Test]
    public async Task GetCategoryTrendsAsync_AveragesOverTheMonthsChosen()
    {
        // Arrange, 60 a month from January to April, 30 in May, 120 in June
        TestingScenario scenario = await SeedAccountAsync();

        for (int month = 1; month <= 4; month++)
        {
            await scenario.TransactionScenario.WithTransaction($"shop-{month}", "main",
                Spend(-60m, 2025, month, "Groceries"));
        }

        await scenario.TransactionScenario.WithTransaction("may", "main", Spend(-30m, 2025, 5, "Groceries"));
        await scenario.TransactionScenario.WithTransaction("june", "main", Spend(-120m, 2025, 6, "Groceries"));

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(
            new TrendCategories { AverageMonths = 2 }, CancellationToken);

        // Assert, June against April and May
        CategoryTrendLine groceries = report.Categories.Single();

        using (Assert.Multiple())
        {
            await Assert.That(report.AverageMonths).IsEqualTo(2);
            await Assert.That(groceries.Average[^1]).IsEqualTo(45m);
            await Assert.That(groceries.Change).IsEqualTo(75m);
            await Assert.That(groceries.ChangePercent).IsEqualTo(167);
        }
    }

    [Test]
    public async Task GetCategoryTrendsAsync_FurthestFromAverageFirst_NewSpendingHasNoPercent()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("may-food", "main", Spend(-60m, 2025, 5, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("june-food", "main", Spend(-120m, 2025, 6, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("may-fun", "main", Spend(-50m, 2025, 5, "Fun")))
            .Do(s => s.TransactionScenario.WithTransaction("june-gift", "main", Spend(-25m, 2025, 6, "Gifts")));

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(new TrendCategories(),
            CancellationToken);

        // Assert, May is the only month before June
        using (Assert.Multiple())
        {
            await Assert.That(report.Categories.Select(static x => (x.Category, x.Change))).IsEquivalentTo(
                [("Groceries", 60m), ("Fun", -50m), ("Gifts", 25m)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(report.Categories.Single(static x => x.Category == "Gifts").ChangePercent).IsNull();
        }
    }

    [Test]
    public async Task GetCategoryTrendsAsync_OneMonth_HasNothingToCompare()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend(-20m, 2025, 6, "Groceries")));

        TrendCategories june = new()
        {
            Filters = new FilterTransactions { FromDate = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(june, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Count).IsEqualTo(1);
            await Assert.That(report.Categories).IsEmpty();
        }
    }

    [Test]
    public async Task GetCategoryTrendsAsync_StartInTheMonthStillGoing_EndsWithIt()
    {
        // Arrange
        await SeedAccountAsync();
        TrendCategories fromJuly = new()
        {
            Filters = new FilterTransactions { FromDate = new DateTime(2025, 7, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(fromJuly, CancellationToken);

        // Assert
        await Assert.That(report.Months.Select(static x => x.MonthNumber)).IsEquivalentTo([7]);
    }

    [Test]
    public async Task GetCategoryTrendsAsync_LeavesOutTransfers()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("may", "main", Spend(-10m, 2025, 5, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("move", "main", Spend(-500m, 2025, 6, "Savings")))
            .Do(s => s.TransactionScenario.WithTransfer("move"));

        // Act
        CategoryTrendsReport report = await BuildSubject().GetCategoryTrendsAsync(new TrendCategories(),
            CancellationToken);

        // Assert
        await Assert.That(report.Categories.Select(static x => x.Category)).IsEquivalentTo(["Groceries"]);
    }

    [Test]
    public async Task GetCategoryComparisonAsync_NoMonths_ComparesTheLastMonthWithTheOneBefore()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("april", "main", Spend(-10m, 2025, 4, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("may", "main", Spend(-40m, 2025, 5, "Groceries")))
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend(-50m, 2025, 6, "Groceries")));

        // Act
        CategoryComparison comparison = await BuildSubject().GetCategoryComparisonAsync(new CompareCategories(),
            CancellationToken);

        // Assert
        CategoryComparisonRow groceries = comparison.Categories.Single();

        using (Assert.Multiple())
        {
            await Assert.That(comparison.Months.Select(static x => x.MonthNumber)).IsEquivalentTo([6, 5, 4],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That((comparison.Month.Year, comparison.Month.MonthNumber)).IsEqualTo((2025, 6));
            await Assert.That(comparison.Against?.MonthNumber).IsEqualTo(5);
            await Assert.That((groceries.Spent, groceries.AgainstSpent)).IsEqualTo((50m, 40m));
            await Assert.That(groceries.ChangePercent).IsEqualTo(25);
        }
    }

    [Test]
    public async Task GetCategoryComparisonAsync_ChosenMonths_LeavesOutTheMonthsBetween()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("last-june", "main", Spend(-80m, 2024, 6, "Eating out")))
            .Do(s => s.TransactionScenario.WithTransaction("between", "main", Spend(-999m, 2024, 12, "Eating out")))
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend(-20m, 2025, 6, "Eating out")))
            .Do(s => s.TransactionScenario.WithTransaction("june-new", "main", Spend(-15m, 2025, 6, "Gifts")));

        // Act
        CategoryComparison comparison = await BuildSubject().GetCategoryComparisonAsync(new CompareCategories
        {
            Month = new DateOnly(2025, 6, 1), AgainstMonth = new DateOnly(2024, 6, 1)
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(comparison.Categories.Select(static x => (x.Category, x.Spent, x.AgainstSpent)))
                .IsEquivalentTo([("Eating out", 20m, 80m), ("Gifts", 15m, 0m)],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(comparison.Categories[0].ChangePercent).IsEqualTo(-75);
            await Assert.That(comparison.Categories[1].ChangePercent).IsNull();
        }
    }

    [Test]
    public async Task GetCategoryComparisonAsync_MonthOutsideTheDates_UsesTheLastInThem()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("last-june", "main", Spend(-80m, 2024, 6, "Fun")))
            .Do(s => s.TransactionScenario.WithTransaction("march", "main", Spend(-20m, 2025, 3, "Fun")));

        CompareCategories request = new()
        {
            Filters = new FilterTransactions
            {
                FromDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ToDate = new DateTime(2025, 3, 31, 23, 59, 59, DateTimeKind.Utc)
            },
            Month = new DateOnly(2024, 6, 1)
        };

        // Act
        CategoryComparison comparison = await BuildSubject().GetCategoryComparisonAsync(request, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(comparison.Month.MonthNumber).IsEqualTo(3);
            await Assert.That(comparison.Against?.MonthNumber).IsEqualTo(2);
            await Assert.That(comparison.Total.Spent).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task GetCategoryComparisonAsync_OneMonth_HasNothingToCompareWith()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend(-20m, 2025, 6, "Fun")));

        CompareCategories request = new()
        {
            Filters = new FilterTransactions { FromDate = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        // Act
        CategoryComparison comparison = await BuildSubject().GetCategoryComparisonAsync(request, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(comparison.Against).IsNull();
            await Assert.That(comparison.Months.Count).IsEqualTo(1);
            await Assert.That(comparison.Categories.Single().AgainstSpent).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetCategoryComparisonAsync_Total_CountsATransactionOnceWhateverItsCategories()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("june", "main",
                Spend(-30m, 2025, 6, "Groceries", "Household")))
            .Do(s => s.TransactionScenario.WithTransaction("june-pay", "main", Spend(1000m, 2025, 6, "Income")));

        // Act
        CategoryComparison comparison = await BuildSubject().GetCategoryComparisonAsync(new CompareCategories(),
            CancellationToken);

        // Assert, money in isn't spending
        using (Assert.Multiple())
        {
            await Assert.That(comparison.Total.Spent).IsEqualTo(30m);

            await Assert.That(comparison.Categories.Select(static x => x.Category))
                .IsEquivalentTo(["Groceries", "Household"]);
        }
    }

    private Task<TestingScenario> SeedAccountAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

    private static TransactionDetails Spend(decimal amount, int year, int month, params string[] classifications) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            OccurredAt = new DateTime(year, month, 10, 12, 0, 0, DateTimeKind.Utc),
            Category = "PURCHASE",
            ProviderClassifications = classifications
        };

    private ReportService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<ReportService>.Instance,
            new FixedTimeProvider(Today), new AccountScope(CurrentUserFor(Username)));
}
