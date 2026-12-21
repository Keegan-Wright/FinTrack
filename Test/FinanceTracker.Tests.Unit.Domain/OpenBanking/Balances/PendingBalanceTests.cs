using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.OpenBanking.Balances;

[Category("Domain")]
public class PendingBalanceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Current = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");

    [Test]
    public async Task PendingOut_CountsOnlyPendingMoneyOut()
    {
        // Arrange, 12.50 and 7.50 pending out, 30 pending in and 100 settled out
        BankTransaction[] transactions =
        [
            Paid(-12.5m, pending: true), Paid(-7.5m, pending: true), Paid(30m, pending: true),
                Paid(-100m, pending: false)
        ];

        // Act
        decimal pendingOut = PendingBalance.PendingOut(transactions);

        // Assert
        await Assert.That(pendingOut).IsEqualTo(20m);
    }

    [Test]
    public async Task PendingOut_NothingPending_IsNothing()
    {
        // Act
        decimal pendingOut = PendingBalance.PendingOut([Paid(-100m, pending: false)]);

        // Assert
        await Assert.That(pendingOut).IsEqualTo(0m);
    }

    [Test]
    [Arguments(500, 20, 480)]
    [Arguments(10, 25, -15)]
    [Arguments(-200, 30, -230)]
    public async Task AfterPending_TakesPendingOffTheCurrentBalance(decimal current, decimal pendingOut,
        decimal expected)
    {
        // Arrange, an available balance with an overdraft in it, which isn't used
        AccountBalance balance = new(current + 1000m, current, DateTime.UtcNow);

        // Act
        decimal afterPending = PendingBalance.AfterPending(balance, pendingOut);

        // Assert
        await Assert.That(afterPending).IsEqualTo(expected);
    }

    [Test]
    public async Task Watched_Account_IsTheBalanceAfterPending()
    {
        // Act
        decimal watched = PendingBalance.Watched(BankAccountKind.Account,
            new AccountBalance(1500m, 500m, DateTime.UtcNow), 20m);

        // Assert
        await Assert.That(watched).IsEqualTo(480m);
    }

    [Test]
    public async Task Watched_Card_IsTheCreditLeft()
    {
        // Act
        decimal watched = PendingBalance.Watched(BankAccountKind.Card,
            new AccountBalance(2800m, -200m, DateTime.UtcNow, 3000m), 20m);

        // Assert
        await Assert.That(watched).IsEqualTo(2800m);
    }

    private static BankTransaction Paid(decimal amount, bool pending) =>
        BankTransaction.Import(Current, new TransactionDetails(Guid.NewGuid().ToString(), "PAYMENT",
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, "PURCHASE", amount, "GBP",
            DateTime.UtcNow, pending, [], TransactionMetadata.None, false));
}
