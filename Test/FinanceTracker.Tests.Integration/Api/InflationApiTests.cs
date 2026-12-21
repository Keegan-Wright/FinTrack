using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The inflation report through the API, over the last 12 full months against the 12 before.
/// </summary>
public class InflationApiTests : IntegrationTestBase
{
    private const int Months = 24;

    [Test]
    public async Task Inflation_ComparesABillAndAPlace_WithAYearEarlier()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService reports = ApiFor(user).Get<IReportService>();

        // Act
        InflationReport report = await reports.GetInflationAsync(new FilterTransactions(), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.MonthsCompared).IsEqualTo(12);
            await Assert.That(report.BillPrices.Single().Name).IsEqualTo("Phone");
            await Assert.That(report.Bills!.ChangePercent).IsEqualTo(10m);
            await Assert.That(report.PlacePrices.Single().Name).IsEqualTo("Corner Shop");
            await Assert.That(report.Places!.ChangePercent).IsEqualTo(5m);
        }
    }

    [Test]
    public async Task Inflation_SomeoneElses_IsNotSeen()
    {
        // Arrange
        await SeedAsync();
        SignedInUser other = await RegisterUserAsync();
        IReportService reports = ApiFor(other).Get<IReportService>();

        // Act
        InflationReport report = await reports.GetInflationAsync(new FilterTransactions(), CancellationToken);

        // Assert
        await Assert.That(report.CanCompare).IsFalse();
    }

    /// <summary>
    /// A phone bill that starts this month, as one from a direct debit does, and a shop, both paid monthly for two
    /// years and dearer in the second.
    /// </summary>
    private async Task<SignedInUser> SeedAsync()
    {
        SignedInUser user = await RegisterUserAsync();
        DateTime now = DateTime.UtcNow;
        DateTime thisMonth = new(now.Year, now.Month, 5, 12, 0, 0, DateTimeKind.Utc);

        List<TransactionDetails> payments = [];

        for (int month = 1; month <= Months; month++)
        {
            bool thisYear = month <= Months / 2;
            DateTime day = thisMonth.AddMonths(-month);
            payments.Add(Details("PHONE CO", thisYear ? -22m : -20m, day));
            payments.Add(Details("CORNER SHOP", thisYear ? -10.5m : -10m, day));
        }

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.TransactionScenario.WithTransactions("current", payments))
            .Do(s => s.BillScenario.WithBill("phone", user.Username, "current", (userId, accountId) =>
                new Bill(userId, accountId, "Phone", "PHONE CO", BillFrequency.Monthly, 22m,
                    DateOnly.FromDateTime(thisMonth), BillSource.Manual)));

        return user;
    }

    private static TransactionDetails Details(string description, decimal amount, DateTime day) =>
        new($"tx-{Guid.NewGuid():N}", description, TransactionType.Debit, "PURCHASE", amount, "GBP", day, false,
            ["Groceries"], TransactionMetadata.None, false);
}
