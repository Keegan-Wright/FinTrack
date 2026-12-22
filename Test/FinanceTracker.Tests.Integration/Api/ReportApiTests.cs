using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The reports through the API, each for October 2026, with a payment outside it to leave out.
/// </summary>
public class ReportApiTests : IntegrationTestBase
{
    private static readonly FilterTransactions October = new()
    {
        FromDate = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
        ToDate = new DateTime(2026, 10, 31, 23, 59, 59, DateTimeKind.Utc)
    };

    [Test]
    public async Task SpentInTimePeriod_ForAMonth_TotalsItsTransactions()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act
        List<SpentInTimePeriodReport> report = await service.GetSpentInTimePeriodReportAsync(October,
            CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Sum(static x => x.TotalTransactions)).IsEqualTo(3);
            await Assert.That(report.Sum(static x => x.TotalIn)).IsEqualTo(1200m);
            await Assert.That(report.Sum(static x => x.TotalOut)).IsEqualTo(-65.5m);
        }
    }

    [Test]
    public async Task AccountBreakdown_ForAMonth_SplitsItByAccount()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act
        List<SpentInAccountReport> report = await service.GetAccountBreakdownReportAsync(October, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        Dictionary<Guid, int> counts = report.ToDictionary(static x => x.AccountId, static x => x.TotalTransactions);

        using (Assert.Multiple())
        {
            await Assert.That(counts[Scenario.AccountMappings["current"]]).IsEqualTo(2);
            await Assert.That(counts[Scenario.AccountMappings["card"]]).IsEqualTo(1);
        }
    }

    [Test]
    public async Task CategoryBreakdown_ForAMonth_SplitsItByTheBanksClassification()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act
        List<SpentInCategoryReport> report = await service.GetCategoryBreakdownReportAsync(October, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        SpentInCategoryReport shopping = report.Single(static x => x.Category == "Shopping");

        using (Assert.Multiple())
        {
            await Assert.That(shopping.TotalTransactions).IsEqualTo(2);
            await Assert.That(shopping.TotalOut).IsEqualTo(-65.5m);
        }
    }

    [Test]
    public async Task TagGroups_ForAMonth_AddsUpEachGroupAgainstTheirSplit()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        ApiSession api = ApiFor(user);
        IClassificationService tags = api.Get<IClassificationService>();

        Classification food = await tags.AddCustomClassificationAsync(new AddClassifications { Tag = "Food" },
            CancellationToken);

        await tags.ChangeTagGroupAsync(food.ClassificationId, new ChangeTagGroup { Group = TagGroup.Need },
            CancellationToken);

        await tags.AddCustomClassificationsToTransactionAsync(new AddCustomClassificationsToTransaction
        {
            TransactionId = Scenario.TransactionMappings["shop"],
            Classifications = [new SelectedCustomClassification { ClassificationId = food.ClassificationId }]
        }, CancellationToken);

        await tags.ChangeTagGroupSplitAsync(new TagGroupSplit { Needs = 60, Wants = 20, Savings = 20 },
            CancellationToken);

        // Act
        TagGroupReport report = await api.Get<IReportService>().GetTagGroupReportAsync(October, CancellationToken);

        // Assert
        TagGroupReportMonth october = report.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(report.HasGroupedTags).IsTrue();
            await Assert.That((report.Split.Needs, report.Split.Wants, report.Split.Savings)).IsEqualTo((60, 20, 20));
            await Assert.That(october.MoneyIn).IsEqualTo(1200m);
            await Assert.That(october.Needs).IsEqualTo(45.5m);
            await Assert.That(october.Other).IsEqualTo(20m);
        }
    }

    [Test]
    public async Task CategoryTrends_SeptemberToOctober_ComparesOctoberWithSeptember()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService service = ApiFor(user).Get<IReportService>();
        TrendCategories request = new()
        {
            Filters = new FilterTransactions
            {
                FromDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), ToDate = October.ToDate
            },
            AverageMonths = 6
        };

        // Act
        CategoryTrendsReport report = await service.GetCategoryTrendsAsync(request, CancellationToken);

        // Assert, only September is before October in the dates
        CategoryTrendLine shopping = report.Categories.Single(static x => x.Category == "Shopping");

        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Select(static x => x.MonthNumber)).IsEquivalentTo([9, 10],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(shopping.Spent[^1]).IsEqualTo(65.5m);
            await Assert.That(shopping.Average[^1]).IsEqualTo(9m);
        }
    }

    [Test]
    public async Task CategoryTrends_AverageOverAYear_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act and assert
        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetCategoryTrendsAsync(
            new TrendCategories { AverageMonths = 13 }, CancellationToken));
    }

    [Test]
    public async Task CategoryComparison_TwoMonths_PutsThemSideBySide()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act
        CategoryComparison comparison = await service.GetCategoryComparisonAsync(new CompareCategories
        {
            Filters = new FilterTransactions { ToDate = October.ToDate },
            Month = new DateOnly(2026, 10, 1),
            AgainstMonth = new DateOnly(2026, 9, 1)
        }, CancellationToken);

        // Assert
        CategoryComparisonRow shopping = comparison.Categories.Single(static x => x.Category == "Shopping");

        using (Assert.Multiple())
        {
            await Assert.That((shopping.Spent, shopping.AgainstSpent)).IsEqualTo((65.5m, 9m));
            await Assert.That((comparison.Total.Spent, comparison.Total.AgainstSpent)).IsEqualTo((65.5m, 9m));
        }
    }

    [Test]
    public async Task CategoryComparison_TheSameMonthTwice_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IReportService service = ApiFor(user).Get<IReportService>();

        // Act and assert
        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetCategoryComparisonAsync(
            new CompareCategories { Month = new DateOnly(2026, 10, 1), AgainstMonth = new DateOnly(2026, 10, 1) },
            CancellationToken));
    }

    /// <summary>
    /// Pay and a shop in the current account, a shop on the card, all in October, and a shop in September.
    /// </summary>
    private async Task<SignedInUser> SeedAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Details("ACME LTD", 1200m, 10, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "current",
                Details("CORNER SHOP", -45.5m, 10, 12, "Shopping")))
            .Do(s => s.TransactionScenario.WithTransaction("online", "card",
                Details("ONLINE SHOP", -20m, 10, 20, "Shopping")))
            .Do(s => s.TransactionScenario.WithTransaction("before", "current",
                Details("CORNER SHOP", -9m, 9, 28, "Shopping")));

        return user;
    }

    private static TransactionDetails Details(string description, decimal amount, int month, int day,
        params string[] classifications)
    {
        TransactionType type = TransactionType.Debit;

        if (amount > 0)
        {
            type = TransactionType.Credit;
        }

        return new TransactionDetails($"tx-{Guid.NewGuid():N}", description, type, "PURCHASE", amount, "GBP",
            new DateTime(2026, month, day, 12, 0, 0, DateTimeKind.Utc), false, classifications,
            TransactionMetadata.None, false);
    }
}
