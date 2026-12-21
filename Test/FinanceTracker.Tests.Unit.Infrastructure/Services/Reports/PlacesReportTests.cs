using FinanceTracker.Contracts.Places;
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
/// The Places report, with today in July 2025, so June is the month just ended.
/// </summary>
public class PlacesReportTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetPlacesAsync_GroupsEachVisitByPlace()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop-1", "main",
                Spend("CARD PAYMENT TO CORNER SHOP 1234 ON 02 MAY", -6m, 2025, 5, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("shop-2", "main",
                Spend("CONTACTLESS CORNER SHOP 5678 GB", -4m, 2025, 6, 20)))
            .Do(s => s.TransactionScenario.WithTransaction("shop-3", "main",
                Spend("CORNER SHOP ****9876", -2m, 2025, 6, 3)));

        // Act
        PlacesReport report = await BuildSubject().GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        PlaceSummary shop = report.Places.Single();

        using (Assert.Multiple())
        {
            await Assert.That(shop.Name).IsEqualTo("Corner Shop");
            await Assert.That(shop.Visits).IsEqualTo(3);
            await Assert.That(shop.Spent).IsEqualTo(12m);
            await Assert.That(shop.Average).IsEqualTo(4m);
            await Assert.That(shop.LastVisit).IsEqualTo(new DateOnly(2025, 6, 20));

            await Assert.That(shop.Monthly).IsEquivalentTo([6m, 6m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(shop.IsRenamed).IsFalse();
        }
    }

    [Test]
    public async Task GetPlacesAsync_MostSpentFirst()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "main", Spend("BEAN CAFE", -3m, 2025, 6, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("grocer", "main", Spend("GROCER", -40m, 2025, 6, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("cinema", "main", Spend("CINEMA", -12m, 2025, 6, 3)));

        // Act
        PlacesReport report = await BuildSubject().GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        await Assert.That(report.Places.Select(static x => x.Name)).IsEquivalentTo(["Grocer", "Cinema", "Bean Cafe"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetPlacesAsync_SpendingOnly_LeavesOutMoneyInAndTransfers()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Spend("CORNER SHOP", -5m, 2025, 6, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main", Spend("CORNER SHOP", 5m, 2025, 6, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main", Spend("ACME PAYROLL", 900m, 2025, 6, 3)))
            .Do(s => s.TransactionScenario.WithTransaction("move", "main", Spend("TO SAVINGS", -50m, 2025, 6, 4)))
            .Do(s => s.TransactionScenario.WithTransfer("move"));

        // Act
        PlacesReport report = await BuildSubject().GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        PlaceSummary shop = report.Places.Single();

        using (Assert.Multiple())
        {
            await Assert.That(shop.Name).IsEqualTo("Corner Shop");
            await Assert.That(shop.Visits).IsEqualTo(1);
            await Assert.That(shop.Spent).IsEqualTo(5m);
        }
    }

    [Test]
    public async Task GetPlacesAsync_FollowsTheFiltersDates()
    {
        // Arrange, July's is in the month still going
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("march", "main", Spend("CORNER SHOP", -1m, 2025, 3, 5)))
            .Do(s => s.TransactionScenario.WithTransaction("may", "main", Spend("CORNER SHOP", -2m, 2025, 5, 5)))
            .Do(s => s.TransactionScenario.WithTransaction("july", "main", Spend("CORNER SHOP", -9m, 2025, 7, 5)));

        FilterTransactions fromApril = new() { FromDate = new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc) };

        // Act
        PlacesReport report = await BuildSubject().GetPlacesAsync(fromApril, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Months.Select(static x => x.MonthNumber)).IsEquivalentTo([4, 5, 6],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(report.Places.Single().Spent).IsEqualTo(2m);
        }
    }

    [Test]
    public async Task GetPlacesAsync_NoSpending_HasNoPlaces()
    {
        // Arrange
        await SeedAccountAsync();

        // Act
        PlacesReport report = await BuildSubject().GetPlacesAsync(new FilterTransactions(), CancellationToken);

        // Assert
        await Assert.That(report.Places).IsEmpty();
    }

    private Task<TestingScenario> SeedAccountAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

    private static TransactionDetails Spend(string description, decimal amount, int year, int month, int day) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Amount = amount,
            Type = decimal.IsNegative(amount) ? TransactionType.Debit : TransactionType.Credit,
            OccurredAt = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Utc),
            Category = "PURCHASE",
            IsPending = false,
            LabelledAsTransfer = false
        };

    private ReportService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<ReportService>.Instance,
            new FixedTimeProvider(Today), new AccountScope(CurrentUserFor(Username)));
}
