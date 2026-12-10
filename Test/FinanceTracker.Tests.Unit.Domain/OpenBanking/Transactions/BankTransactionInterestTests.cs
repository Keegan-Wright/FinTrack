using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.OpenBanking.Transactions;

[Category("Domain")]
public class BankTransactionInterestTests
{
    private static readonly DateTime OccurredAt = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    [Arguments("INTEREST", 4.20, true)]
    [Arguments("interest", 4.20, true)]
    [Arguments("INTEREST", -4.20, false)]
    [Arguments("CREDIT", 4.20, false)]
    public async Task IsInterest_NothingChosen_FollowsTheBanksCategory(string category, double amount, bool expected) =>
        await Assert.That(Transaction(category, (decimal)amount).IsInterest).IsEqualTo(expected);

    [Test]
    public async Task ChooseInterest_MoneyInTheBankMissed_IsKept()
    {
        // Arrange
        BankTransaction transaction = Transaction("CREDIT", 4.20m);

        // Act
        bool changed = transaction.ChooseInterest(true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.IsInterest).IsTrue();
            await Assert.That(transaction.InterestChosen).IsTrue();
        }
    }

    [Test]
    public async Task ChooseInterest_NotInterestTheBankSaysIs_IsKept()
    {
        // Arrange
        BankTransaction transaction = Transaction("INTEREST", 4.20m);

        // Act
        transaction.ChooseInterest(false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.IsInterest).IsFalse();
            await Assert.That(transaction.InterestChosen).IsFalse();
        }
    }

    [Test]
    public async Task ChooseInterest_TheSameAsTheBank_GoesBackToFollowingIt()
    {
        // Arrange
        BankTransaction transaction = Transaction("INTEREST", 4.20m);
        transaction.ChooseInterest(false);

        // Act
        bool changed = transaction.ChooseInterest(true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.IsInterest).IsTrue();
            await Assert.That(transaction.InterestChosen).IsNull();
        }
    }

    [Test]
    public async Task ChooseInterest_NothingNew_SaysNothingChanged()
    {
        // Arrange
        BankTransaction transaction = Transaction("INTEREST", 4.20m);

        // Act
        bool changed = transaction.ChooseInterest(true);

        // Assert
        await Assert.That(changed).IsFalse();
    }

    [Test]
    public async Task ChooseInterest_MoneyOut_Throws()
    {
        // Arrange
        BankTransaction transaction = Transaction("PURCHASE", -4.20m);

        // Act, Assert
        await Assert.That(() => transaction.ChooseInterest(true)).Throws<DomainRuleException>();
    }

    private static BankTransaction Transaction(string category, decimal amount) =>
        BankTransaction.Import(new BankAccount(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "SAVINGS", "Saver", "GBP"),
            new TransactionDetails(Guid.NewGuid().ToString(), "INTEREST PAID",
                amount < 0 ? TransactionType.Debit : TransactionType.Credit, category, amount, "GBP", OccurredAt,
                false, [], TransactionMetadata.None, false));
}
