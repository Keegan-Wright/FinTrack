using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.UnusualActivity;

namespace FinanceTracker.Tests.Unit.Domain.UnusualActivity;

[Category("Domain")]
public class UnusualActivityCheckerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Current = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");
    private static readonly BankAccount Joint = new(UserId, Guid.NewGuid(), "acc-2", "TRANSACTION", "Joint", "GBP");
    private static readonly DateTime Monday = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Duplicates_SameAmountAndDescriptionWithinTwoDays_IsAPair()
    {
        // Arrange
        BankTransaction first = Payment("STREAMCO", -9.99m, Monday);
        BankTransaction second = Payment("streamco ", -9.99m, Monday.AddDays(1));

        // Act
        IReadOnlyList<DuplicatePayment> duplicates = UnusualActivityChecker.Duplicates([second, first], AllNew);

        // Assert
        await Assert.That(duplicates).IsEquivalentTo([new DuplicatePayment(first, second)]);
    }

    [Test]
    [Arguments(3, -9.99, "STREAMCO", false)]
    [Arguments(1, -10.99, "STREAMCO", false)]
    [Arguments(1, -9.99, "OTHERCO", false)]
    [Arguments(1, -9.99, "STREAMCO", true)]
    public async Task Duplicates_NotAlikeOrTooFarApartOrPending_IsNone(int daysApart, decimal amount,
        string description, bool pending)
    {
        // Arrange
        BankTransaction first = Payment("STREAMCO", -9.99m, Monday);
        BankTransaction second = Payment(description, amount, Monday.AddDays(daysApart), pending: pending);

        // Act
        IReadOnlyList<DuplicatePayment> duplicates = UnusualActivityChecker.Duplicates([first, second], AllNew);

        // Assert
        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_OnDifferentAccounts_IsNone()
    {
        // Act
        IReadOnlyList<DuplicatePayment> duplicates = UnusualActivityChecker.Duplicates(
            [Payment("STREAMCO", -9.99m, Monday), Payment("STREAMCO", -9.99m, Monday, Joint)], AllNew);

        // Assert
        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_MoneyInOrTransfers_IsNone()
    {
        // Arrange
        BankTransaction moveOne = Payment("TO SAVINGS", -50m, Monday);
        BankTransaction moveTwo = Payment("TO SAVINGS", -50m, Monday);
        moveOne.MarkAsTransfer(Monday);
        moveTwo.MarkAsTransfer(Monday);

        // Act
        IReadOnlyList<DuplicatePayment> duplicates = UnusualActivityChecker.Duplicates(
            [Payment("REFUND", 5m, Monday), Payment("REFUND", 5m, Monday), moveOne, moveTwo], AllNew);

        // Assert
        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_BothSeenBefore_IsNotSaidAgain()
    {
        // Arrange
        BankTransaction first = Payment("STREAMCO", -9.99m, Monday);
        BankTransaction second = Payment("STREAMCO", -9.99m, Monday);

        // Act
        IReadOnlyList<DuplicatePayment> duplicates =
            UnusualActivityChecker.Duplicates([first, second], static _ => false);

        // Assert
        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_ThreeInARow_PairsEachWithTheOneBefore()
    {
        // Arrange
        BankTransaction first = Payment("CAFE", -3m, Monday);
        BankTransaction second = Payment("CAFE", -3m, Monday.AddHours(1));
        BankTransaction third = Payment("CAFE", -3m, Monday.AddHours(2));

        // Act
        IReadOnlyList<DuplicatePayment> duplicates =
            UnusualActivityChecker.Duplicates([third, first, second], AllNew);

        // Assert
        await Assert.That(duplicates).IsEquivalentTo([
            new DuplicatePayment(first, second), new DuplicatePayment(second, third)
        ]);
    }

    [Test]
    [Arguments("MONTHLY STATEMENT", "FEE_CHARGE")]
    [Arguments("INTEREST", "INTEREST")]
    [Arguments("UNARRANGED OVERDRAFT FEE", "DEBIT")]
    [Arguments("overdraft   interest charged", "DEBIT")]
    [Arguments("MONTHLY ACCOUNT FEE", "PURCHASE")]
    [Arguments("UNPAID ITEM CHARGE", "DEBIT")]
    public async Task IsBankCharge_ByCategoryOrWords_IsACharge(string description, string category) =>
        await Assert.That(UnusualActivityChecker.IsBankCharge(Payment(description, -15m, Monday, category: category)))
            .IsTrue();

    [Test]
    public async Task IsBankCharge_ByClassification_IsACharge() =>
        await Assert.That(UnusualActivityChecker.IsBankCharge(
            Payment("ACCOUNT MAINTENANCE", -5m, Monday, classifications: ["Bank charges"]))).IsTrue();

    [Test]
    [Arguments("EV CHARGE POINT", "PURCHASE", -12)]
    [Arguments("NON-STERLING TRANSACTION FEE", "PURCHASE", -0.5)]
    [Arguments("CORNER SHOP", "PURCHASE", -4)]
    [Arguments("INTEREST", "INTEREST", 1.2)]
    public async Task IsBankCharge_ShopsForeignFeesAndInterestPaidToYou_IsNotACharge(string description,
        string category, decimal amount) =>
        await Assert.That(UnusualActivityChecker.IsBankCharge(Payment(description, amount, Monday,
            category: category))).IsFalse();

    [Test]
    public async Task EndedBillCharged_PaidAfterTheUserEndedIt_IsThatBill()
    {
        // Arrange
        Bill bill = Streaming();
        bill.EndByUser(new DateOnly(2026, 11, 30));

        // Act
        Bill? charged = UnusualActivityChecker.EndedBillCharged([bill], Payment("STREAMCO", -9.99m, Monday),
            TimeZoneInfo.Utc);

        // Assert
        await Assert.That(charged).IsSameReferenceAs(bill);
    }

    [Test]
    public async Task EndedBillCharged_PaidBeforeItEnded_IsNone()
    {
        // Arrange
        Bill bill = Streaming();
        bill.EndByUser(new DateOnly(2026, 12, 7));

        // Act
        Bill? charged = UnusualActivityChecker.EndedBillCharged([bill], Payment("STREAMCO", -9.99m, Monday),
            TimeZoneInfo.Utc);

        // Assert
        await Assert.That(charged).IsNull();
    }

    [Test]
    public async Task EndedBillCharged_EndedBySync_IsNone()
    {
        // Arrange, e.g. its standing order was cancelled, which the bank says
        Bill bill = Streaming();
        bill.End(new DateOnly(2026, 11, 30));

        // Act
        Bill? charged = UnusualActivityChecker.EndedBillCharged([bill], Payment("STREAMCO", -9.99m, Monday),
            TimeZoneInfo.Utc);

        // Assert
        await Assert.That(charged).IsNull();
    }

    [Test]
    [Arguments("STREAMCO", -30, false)]
    [Arguments("OTHERCO", -9.99, false)]
    [Arguments("STREAMCO", -9.99, true)]
    public async Task EndedBillCharged_AnotherPaymentOrAccount_IsNone(string description, decimal amount,
        bool otherAccount)
    {
        // Arrange
        Bill bill = Streaming();
        bill.EndByUser(new DateOnly(2026, 11, 30));
        BankAccount account = otherAccount ? Joint : Current;

        // Act
        Bill? charged = UnusualActivityChecker.EndedBillCharged([bill], Payment(description, amount, Monday, account),
            TimeZoneInfo.Utc);

        // Assert
        await Assert.That(charged).IsNull();
    }

    private static bool AllNew(BankTransaction transaction) => true;

    private static Bill Streaming() =>
        new(UserId, Current.Id, "Streaming", "STREAMCO", BillFrequency.Monthly, 9.99m, new DateOnly(2026, 1, 7),
            BillSource.Manual);

    private static BankTransaction Payment(string description, decimal amount, DateTime at,
        BankAccount? account = null, bool pending = false, string category = "PURCHASE",
        IReadOnlyCollection<string>? classifications = null) =>
        BankTransaction.Import(account ?? Current, new TransactionDetails(Guid.NewGuid().ToString(), description,
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, category, amount, "GBP", at, pending,
            classifications ?? [], TransactionMetadata.None, false));
}
