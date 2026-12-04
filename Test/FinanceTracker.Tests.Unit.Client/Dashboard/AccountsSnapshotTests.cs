using Bunit;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Account;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class AccountsSnapshotTests : ComponentTestBase
{
    [Test]
    public async Task Render_MoneyPendingOut_SaysWhatsLeftAfterIt()
    {
        // Arrange, an overdraft making more available, which is left unsaid while money is pending
        using CultureScope culture = new();
        AccountAndTransactions account = Account(500m, available: 1500m, pendingOut: 40m);

        // Act
        IRenderedComponent<AccountsSnapshot> cut = Render<AccountsSnapshot>(p => p.Add(x => x.Accounts, [account]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£460.00 after pending");
            await Assert.That(cut.Markup).DoesNotContain("available");
        }
    }

    [Test]
    public async Task Render_NothingPending_SaysTheAvailableBalanceWhenItDiffers()
    {
        // Arrange
        using CultureScope culture = new();
        AccountAndTransactions account = Account(500m, available: 1500m);

        // Act
        IRenderedComponent<AccountsSnapshot> cut = Render<AccountsSnapshot>(p => p.Add(x => x.Accounts, [account]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£1,500.00 available");
            await Assert.That(cut.Markup).DoesNotContain("after pending");
        }
    }

    private static AccountAndTransactions Account(decimal balance, decimal available, decimal pendingOut = 0m) => new()
    {
        AccountId = Guid.NewGuid(),
        AccountName = "Current",
        ProviderName = "Bank one",
        Logo = [],
        AccountType = "TRANSACTION",
        AccountBalance = balance,
        AvailableBalance = available,
        PendingOut = pendingOut,
        BalanceAfterPending = balance - pendingOut
    };
}
