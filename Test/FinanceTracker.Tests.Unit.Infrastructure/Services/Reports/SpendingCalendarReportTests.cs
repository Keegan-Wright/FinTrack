using FinanceTracker.Contracts.Reports.Calendar;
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
/// The calendar heatmap, with today 15 July 2025.
/// </summary>
public class SpendingCalendarReportTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetSpendingCalendarAsync_AddsUpEachDay()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("one", "main", Spend("CORNER SHOP", -6m, 2025, 7, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("two", "main", Spend("BEAN CAFE", -4m, 2025, 7, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("three", "main", Spend("GROCER", -20m, 2025, 7, 9)));

        // Act
        SpendingCalendar calendar =
            await BuildSubject().GetSpendingCalendarAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(calendar.Days.Select(static x => (x.Date, x.Spent, x.Payments))).IsEquivalentTo([
                (new DateOnly(2025, 7, 2), 10m, 2),
                (new DateOnly(2025, 7, 9), 20m, 1)
            ], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(calendar.From).IsEqualTo(new DateOnly(2025, 7, 2));
            await Assert.That(calendar.To).IsEqualTo(new DateOnly(2025, 7, 15));
            await Assert.That(calendar.Today).IsEqualTo(new DateOnly(2025, 7, 15));
        }
    }

    [Test]
    public async Task GetSpendingCalendarAsync_SpendingOnly_LeavesOutMoneyInAndTransfers()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Spend("CORNER SHOP", -5m, 2025, 7, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main", Spend("CORNER SHOP", 5m, 2025, 7, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main", Spend("ACME PAYROLL", 900m, 2025, 7, 3)))
            .Do(s => s.TransactionScenario.WithTransaction("move", "main", Spend("TO SAVINGS", -50m, 2025, 7, 4)))
            .Do(s => s.TransactionScenario.WithTransfer("move"));

        // Act
        SpendingCalendar calendar =
            await BuildSubject().GetSpendingCalendarAsync(new FilterTransactions(), CancellationToken);

        // Assert
        SpendingDay day = calendar.Days.Single();

        using (Assert.Multiple())
        {
            await Assert.That(day.Date).IsEqualTo(new DateOnly(2025, 7, 1));
            await Assert.That(day.Spent).IsEqualTo(5m);
        }
    }

    [Test]
    public async Task GetSpendingCalendarAsync_FollowsTheFiltersDates()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.TransactionScenario.WithTransaction("april", "main", Spend("CORNER SHOP", -1m, 2025, 4, 30)))
            .Do(s => s.TransactionScenario.WithTransaction("may", "main", Spend("CORNER SHOP", -2m, 2025, 5, 5)))
            .Do(s => s.TransactionScenario.WithTransaction("june", "main", Spend("CORNER SHOP", -3m, 2025, 6, 1)));

        FilterTransactions may = new()
        {
            FromDate = new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2025, 5, 31, 0, 0, 0, DateTimeKind.Utc)
        };

        // Act
        SpendingCalendar calendar = await BuildSubject().GetSpendingCalendarAsync(may, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(calendar.From).IsEqualTo(new DateOnly(2025, 5, 1));
            await Assert.That(calendar.To).IsEqualTo(new DateOnly(2025, 5, 31));
            await Assert.That(calendar.Days.Select(static x => x.Spent)).IsEquivalentTo([2m]);
        }
    }

    [Test]
    public async Task GetSpendingCalendarAsync_WithPay_HasThePaydaysAndTheNext()
    {
        // Arrange, paid on the last working day
        await SeedAccountAsync()
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "main", new DateOnly(2025, 4, 30),
                new DateOnly(2025, 5, 30), new DateOnly(2025, 6, 30)));

        FilterTransactions fromMay = new() { FromDate = new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc) };

        // Act
        SpendingCalendar calendar = await BuildSubject().GetSpendingCalendarAsync(fromMay, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(calendar.Paydays).IsEquivalentTo([new DateOnly(2025, 5, 30), new DateOnly(2025, 6, 30)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(calendar.NextPayday).IsEqualTo(new DateOnly(2025, 7, 31));
        }
    }

    [Test]
    public async Task GetSpendingCalendarAsync_WithoutPay_HasNoPaydays()
    {
        // Arrange
        await SeedAccountAsync();

        // Act
        SpendingCalendar calendar =
            await BuildSubject().GetSpendingCalendarAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(calendar.Days).IsEmpty();
            await Assert.That(calendar.Paydays).IsEmpty();
            await Assert.That(calendar.NextPayday).IsNull();
            await Assert.That(calendar.From).IsEqualTo(new DateOnly(2025, 7, 15));
        }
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
