using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The calendar heatmap through the API, two payments on the 10th of last month.
/// </summary>
public class SpendingCalendarApiTests : IntegrationTestBase
{
    [Test]
    public async Task SpendingCalendar_AddsUpEachDay()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IReportService reports = ApiFor(user).Get<IReportService>();

        // Act
        SpendingCalendar calendar = await reports.GetSpendingCalendarAsync(new FilterTransactions(),
            CancellationToken);

        // Assert
        SpendingDay day = calendar.Days.Single();

        using (Assert.Multiple())
        {
            await Assert.That(day.Date).IsEqualTo(DateOnly.FromDateTime(LastMonth()));
            await Assert.That(day.Spent).IsEqualTo(9m);
            await Assert.That(day.Payments).IsEqualTo(2);
        }
    }

    [Test]
    public async Task SpendingCalendar_SomeoneElses_IsNotSeen()
    {
        // Arrange
        await SeedAsync();
        SignedInUser other = await RegisterUserAsync();
        IReportService reports = ApiFor(other).Get<IReportService>();

        // Act
        SpendingCalendar calendar = await reports.GetSpendingCalendarAsync(new FilterTransactions(),
            CancellationToken);

        // Assert
        await Assert.That(calendar.Days).IsEmpty();
    }

    private async Task<SignedInUser> SeedAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "current", Details("CORNER SHOP", -5m)))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "current", Details("BEAN CAFE", -4m)));

        return user;
    }

    private static DateTime LastMonth()
    {
        DateTime now = DateTime.UtcNow;

        return new DateTime(now.Year, now.Month, 10, 12, 0, 0, DateTimeKind.Utc).AddMonths(-1);
    }

    private static TransactionDetails Details(string description, decimal amount) =>
        new($"tx-{Guid.NewGuid():N}", description, TransactionType.Debit, "PURCHASE", amount, "GBP", LastMonth(), false,
            [], TransactionMetadata.None, false);
}
