using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.MoneyOwed;

[Category("Domain")]
public class ExpectedMoneyTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Current = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");
    private static readonly DateOnly PaidOn = new(2026, 12, 1);

    [Test]
    public async Task New_KeepsThePaymentAsItWas()
    {
        // Arrange
        BankTransaction payment = Payment(-60m);

        // Act
        ExpectedMoney expected = new(UserId, payment, PaidOn, 30m, "  Sam  ", PaidOn.AddDays(14));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(expected.TransactionId).IsEqualTo(payment.Id);
            await Assert.That(expected.Description).IsEqualTo("CONCERT TICKETS");
            await Assert.That(expected.Paid).IsEqualTo(60m);
            await Assert.That(expected.Amount).IsEqualTo(30m);
            await Assert.That(expected.From).IsEqualTo("Sam");
            await Assert.That(expected.IsBack).IsFalse();
        }
    }

    [Test]
    public async Task New_ForMoneyIn_IsRefused() =>
        await Assert.That(() => new ExpectedMoney(UserId, Payment(60m), PaidOn, 30m, null, PaidOn.AddDays(14)))
            .Throws<DomainRuleException>();

    [Test]
    [Arguments(0, 14)]
    [Arguments(30, -1)]
    public async Task New_NothingExpectedOrDueBeforeItWasPaid_IsRefused(int amount, int days) =>
        await Assert.That(() => new ExpectedMoney(UserId, Payment(-60m), PaidOn, amount, null, PaidOn.AddDays(days)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task New_WhoFromTooLong_IsRefused() =>
        await Assert.That(() => new ExpectedMoney(UserId, Payment(-60m), PaidOn, 30m,
            new string('a', ExpectedMoney.MaxFromLength + 1), PaidOn.AddDays(14))).Throws<DomainRuleException>();

    [Test]
    public async Task IsLate_StillToComeAfterTheDay_IsLate()
    {
        // Arrange
        ExpectedMoney expected = new(UserId, Payment(-60m), PaidOn, 60m, null, PaidOn.AddDays(14));

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(expected.IsLate(PaidOn.AddDays(14))).IsFalse();
            await Assert.That(expected.IsLate(PaidOn.AddDays(15))).IsTrue();
        }
    }

    [Test]
    public async Task IsLate_TickedOff_IsNotLate()
    {
        // Arrange
        ExpectedMoney expected = new(UserId, Payment(-60m), PaidOn, 60m, null, PaidOn.AddDays(14));

        // Act
        expected.TickedOff(PaidOn.AddDays(20));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(expected.IsLate(PaidOn.AddDays(30))).IsFalse();
            await Assert.That(expected.BackOn).IsEqualTo(PaidOn.AddDays(20));
            await Assert.That(expected.BackTransactionId).IsNull();
        }
    }

    private static BankTransaction Payment(decimal amount) =>
        BankTransaction.Import(Current, new TransactionDetails(Guid.NewGuid().ToString(), "CONCERT TICKETS",
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, "PURCHASE", amount, "GBP",
            new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), false, [], TransactionMetadata.None, false));
}
