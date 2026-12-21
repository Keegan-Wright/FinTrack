using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// The health figures and the savings account switch through the API, over last month.
/// </summary>
public class HealthApiTests : IntegrationTestBase
{
    [Test]
    public async Task Health_LastMonth_GivesItsFigures()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IHealthService service = ApiFor(user).Get<IHealthService>();

        // Act
        HealthFigures figures = await service.GetHealthAsync(CancellationToken);

        // Assert
        HealthMonth last = figures.Months[^1];

        using (Assert.Multiple())
        {
            await Assert.That(last.MoneyIn).IsEqualTo(2000m);
            await Assert.That(last.Flexible).IsEqualTo(500m);
            await Assert.That(last.SavingsRate).IsEqualTo(0);
            await Assert.That(figures.Pointers).Contains("Saving under 10% of income");
        }
    }

    [Test]
    public async Task Savings_OwnAccount_CanBeTurnedOn()
    {
        // Arrange
        SignedInUser user = await SeedAsync();
        IAccountService accounts = ApiFor(user).Get<IAccountService>();
        Guid currentId = Scenario.AccountMappings["current"];

        // Act
        await accounts.ChangeSavingsAsync(currentId, new ChangeAccountSavings { IsSavings = true }, CancellationToken);

        // Assert
        AccountAndTransactions current = await accounts.GetAccountsAndMostRecentTransactionsAsync(0, CancellationToken)
            .SingleAsync(x => x.AccountId == currentId, CancellationToken);

        await Assert.That(current.IsSavings).IsTrue();
    }

    [Test]
    public async Task Savings_SomeoneElsesAccount_IsRefused()
    {
        // Arrange
        await SeedAsync();
        SignedInUser other = await RegisterUserAsync();
        IAccountService accounts = ApiFor(other).Get<IAccountService>();

        // Act and assert
        await Assert.ThrowsAsync<HttpRequestException>(() => accounts.ChangeSavingsAsync(
            Scenario.AccountMappings["current"], new ChangeAccountSavings { IsSavings = true }, CancellationToken));
    }

    /// <summary>
    /// Pay and a shop in the current account, on the 10th of last month.
    /// </summary>
    private async Task<SignedInUser> SeedAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Details(2000m)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "current", Details(-500m)));

        return user;
    }

    private static TransactionDetails Details(decimal amount)
    {
        DateTime now = DateTime.UtcNow;
        DateTime lastMonth = new DateTime(now.Year, now.Month, 10, 12, 0, 0, DateTimeKind.Utc).AddMonths(-1);
        TransactionType type = TransactionType.Debit;

        if (amount > 0)
        {
            type = TransactionType.Credit;
        }

        return new TransactionDetails($"tx-{Guid.NewGuid():N}", "PLACEHOLDER", type, "PURCHASE", amount, "GBP",
            lastMonth, false, [], TransactionMetadata.None, false);
    }
}
