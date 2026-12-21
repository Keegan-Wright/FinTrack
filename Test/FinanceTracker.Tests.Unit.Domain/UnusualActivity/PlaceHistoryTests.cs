using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Places;
using FinanceTracker.Domain.UnusualActivity;

namespace FinanceTracker.Tests.Unit.Domain.UnusualActivity;

[Category("Domain")]
public class PlaceHistoryTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Current = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");
    private static readonly DateTime Monday = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task IsFirstVisit_NeverPaidThereBefore_IsTrue()
    {
        // Arrange
        BankTransaction sofa = Payment("CARD PAYMENT TO SOFA WORLD 1234", -650m, Monday);

        PlaceHistory history = new([Payment("CORNER SHOP", -4m, Monday.AddDays(-30)), sofa],
            PlaceNamer.AsTheBankDoes());

        // Act & Assert
        await Assert.That(history.IsFirstVisit(sofa)).IsTrue();
    }

    [Test]
    public async Task IsFirstVisit_PaidThereBeforeUnderAnotherDescription_IsFalse()
    {
        // Arrange
        BankTransaction sofa = Payment("CARD PAYMENT TO SOFA WORLD 1234", -650m, Monday);

        PlaceHistory history = new([Payment("CONTACTLESS SOFA WORLD GB", -20m, Monday.AddMonths(-6)), sofa],
            PlaceNamer.AsTheBankDoes());

        // Act & Assert
        await Assert.That(history.IsFirstVisit(sofa)).IsFalse();
    }

    [Test]
    public async Task IsFirstVisit_OnlyMoneyBackOrATransferThereBefore_IsTrue()
    {
        // Arrange
        BankTransaction refund = Payment("SOFA WORLD", 20m, Monday.AddDays(-10));
        BankTransaction moved = Payment("SOFA WORLD", -20m, Monday.AddDays(-9));
        moved.MarkAsTransfer(Monday);
        BankTransaction sofa = Payment("SOFA WORLD", -650m, Monday);
        PlaceHistory history = new([refund, moved, sofa], PlaceNamer.AsTheBankDoes());

        // Act & Assert
        await Assert.That(history.IsFirstVisit(sofa)).IsTrue();
    }

    [Test]
    public async Task IsFirstVisit_MergedWithAPlacePaidBefore_IsFalse()
    {
        // Arrange, the user named both "Furniture"
        BankTransaction sofa = Payment("SOFA WORLD", -650m, Monday);

        PlaceNamer places = new([
            new PlaceRename(UserId, "Sofa World", "Furniture"),
            new PlaceRename(UserId, "Chair Barn", "Furniture")
        ]);

        PlaceHistory history = new([Payment("CHAIR BARN", -80m, Monday.AddMonths(-2)), sofa], places);

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.IsFirstVisit(sofa)).IsFalse();
            await Assert.That(history.PlaceOf(sofa)).IsEqualTo("Furniture");
        }
    }

    [Test]
    public async Task IsFirstVisit_TwoPaymentsThere_OnlyTheEarlierIsFirst()
    {
        // Arrange
        BankTransaction first = Payment("SOFA WORLD", -650m, Monday);
        BankTransaction second = Payment("SOFA WORLD", -650m, Monday.AddHours(1));
        PlaceHistory history = new([second, first], PlaceNamer.AsTheBankDoes());

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.IsFirstVisit(first)).IsTrue();
            await Assert.That(history.IsFirstVisit(second)).IsFalse();
        }
    }

    private static BankTransaction Payment(string description, decimal amount, DateTime at) =>
        BankTransaction.Import(Current, new TransactionDetails(Guid.NewGuid().ToString(), description,
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, "PURCHASE", amount, "GBP", at, false, [],
            TransactionMetadata.None, false));
}
