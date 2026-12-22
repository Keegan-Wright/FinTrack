using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.OpenBanking.Transactions;

[Category("Domain")]
public class BankTransactionPurchaseDatesTests
{
    // Just before midnight in UTC, already 2 June in London's summer time
    private static readonly DateTime OccurredAt = new(2026, 6, 1, 23, 30, 0, DateTimeKind.Utc);

    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    [Test]
    public async Task ChangePurchaseDates_MoneyOut_KeepsBoth()
    {
        // Arrange
        BankTransaction transaction = Transaction(-249.99m);

        // Act
        bool changed = transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), new DateOnly(2028, 6, 2), London);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.ReturnBy).IsEqualTo(new DateOnly(2026, 7, 2));
            await Assert.That(transaction.WarrantyUntil).IsEqualTo(new DateOnly(2028, 6, 2));
        }
    }

    [Test]
    public async Task ChangePurchaseDates_Nulls_ClearThem()
    {
        // Arrange
        BankTransaction transaction = Transaction(-249.99m);
        transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), new DateOnly(2028, 6, 2), London);

        // Act
        bool changed = transaction.ChangePurchaseDates(null, null, London);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.ReturnBy).IsNull();
            await Assert.That(transaction.WarrantyUntil).IsNull();
        }
    }

    [Test]
    public async Task ChangePurchaseDates_NothingNew_SaysNothingChanged()
    {
        // Arrange
        BankTransaction transaction = Transaction(-249.99m);
        transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), null, London);

        // Act
        bool changed = transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), null, London);

        // Assert
        await Assert.That(changed).IsFalse();
    }

    [Test]
    public async Task ChangePurchaseDates_TheDayItWasBoughtWhereTheUserIs_IsAllowed()
    {
        // Arrange
        BankTransaction transaction = Transaction(-5m);

        // Act
        transaction.ChangePurchaseDates(new DateOnly(2026, 6, 2), new DateOnly(2026, 6, 2), London);

        // Assert
        await Assert.That(transaction.ReturnBy).IsEqualTo(new DateOnly(2026, 6, 2));
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ChangePurchaseDates_BeforeTheDayItWasBought_Throws(bool returnBy)
    {
        // Arrange
        BankTransaction transaction = Transaction(-5m);
        DateOnly dayBefore = new(2026, 6, 1);
        DateOnly? returnByDay = returnBy ? dayBefore : null;
        DateOnly? warrantyDay = returnBy ? null : dayBefore;

        // Act, Assert
        await Assert.That(() => transaction.ChangePurchaseDates(returnByDay, warrantyDay, London))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangePurchaseDates_MoneyIn_Throws()
    {
        // Arrange
        BankTransaction transaction = Transaction(20m);

        // Act, Assert
        await Assert.That(() => transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), null, London))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangePurchaseDates_ClearingOnMoneyIn_IsAllowed()
    {
        // Arrange
        BankTransaction transaction = Transaction(20m);

        // Act
        bool changed = transaction.ChangePurchaseDates(null, null, London);

        // Assert
        await Assert.That(changed).IsFalse();
    }

    [Test]
    public async Task TakeAnnotationsFrom_TakesTheOtherCopysDatesWhereItHasNone()
    {
        // Arrange
        BankTransaction transaction = Transaction(-249.99m);
        transaction.ChangePurchaseDates(new DateOnly(2026, 7, 2), null, London);
        BankTransaction other = Transaction(-249.99m);
        other.ChangePurchaseDates(new DateOnly(2026, 7, 10), new DateOnly(2028, 6, 2), London);

        // Act
        transaction.TakeAnnotationsFrom(other, withSplit: false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.ReturnBy).IsEqualTo(new DateOnly(2026, 7, 2));
            await Assert.That(transaction.WarrantyUntil).IsEqualTo(new DateOnly(2028, 6, 2));
        }
    }

    private static BankTransaction Transaction(decimal amount) =>
        BankTransaction.Import(new BankAccount(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "TRANSACTION", "Current",
            "GBP"),
            new TransactionDetails(Guid.NewGuid().ToString(), "SHOP",
                amount < 0 ? TransactionType.Debit : TransactionType.Credit, "PURCHASE", amount, "GBP", OccurredAt,
                false, [], TransactionMetadata.None, false));
}
