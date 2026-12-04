using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastBillsTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly BankAccount Current = new(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "TRANSACTION",
        "Current", "GBP");

    [Test]
    public async Task Due_UpcomingPeriod_LandsOnItsDueDayForWhatsExpected()
    {
        // Arrange
        BillPeriod period = new(Today.AddDays(5), 45m, BillState.Upcoming, 0, null, []);

        // Act
        ForecastItem item = ForecastBills.Due("Phone", AccountId, [period], Today, ForecastItemKind.Bill, null)
            .Single();

        // Assert
        await Assert.That(item).IsEqualTo(new ForecastItem(Today.AddDays(5), AccountId, -45m, "Phone",
            ForecastItemKind.Bill));
    }

    [Test]
    public async Task Due_DueDaysAgoNotPaid_LandsToday()
    {
        // Arrange
        BillPeriod period = new(Today.AddDays(-2), 45m, BillState.Upcoming, 0, null, []);

        // Act
        ForecastItem item = ForecastBills.Due("Phone", AccountId, [period], Today, ForecastItemKind.Bill, null)
            .Single();

        // Assert
        await Assert.That(item.On).IsEqualTo(Today);
    }

    [Test]
    public async Task Due_PaidOrLate_IsLeftOut()
    {
        // Arrange
        BillPeriod paid = new(Today.AddDays(-1), 45m, BillState.Paid, 45m, Today.AddDays(-1), [Guid.NewGuid()]);
        BillPeriod changed = new(Today, 45m, BillState.Changed, 50m, Today, [Guid.NewGuid()]);
        BillPeriod late = new(Today.AddDays(-10), 45m, BillState.Late, 0, null, []);

        // Act
        IEnumerable<ForecastItem> items = ForecastBills.Due("Phone", AccountId, [paid, changed, late], Today,
            ForecastItemKind.Bill, null);

        // Assert
        await Assert.That(items).IsEmpty();
    }

    [Test]
    public async Task Due_MovedToAnAccount_SaysSo()
    {
        // Arrange
        Guid cardId = Guid.NewGuid();
        BillPeriod period = new(Today.AddDays(5), 200m, BillState.Upcoming, 0, null, []);

        // Act
        ForecastItem item = ForecastBills.Due("Card", AccountId, [period], Today, ForecastItemKind.Bill, cardId)
            .Single();

        // Assert
        await Assert.That(item.MovedTo).IsEqualTo(cardId);
    }

    [Test]
    public async Task MovedTo_LatestPaymentMatchedAsAMove_IsItsPartnerAccount()
    {
        // Arrange, an older payment that wasn't a move, then one that was
        Guid cardId = Guid.NewGuid();
        BankTransaction older = Paid(new DateTime(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc));
        BankTransaction latest = Paid(new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc));
        latest.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, cardId, DateTime.UtcNow));

        // Act
        Guid? movedTo = ForecastBills.MovedTo([latest, older]);

        // Assert
        await Assert.That(movedTo).IsEqualTo(cardId);
    }

    [Test]
    public async Task MovedTo_LatestPaymentNotAMove_IsNull()
    {
        // Arrange
        BankTransaction older = Paid(new DateTime(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc));
        older.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Guid.NewGuid(), DateTime.UtcNow));
        BankTransaction latest = Paid(new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc));

        // Act
        Guid? movedTo = ForecastBills.MovedTo([older, latest]);

        // Assert
        await Assert.That(movedTo).IsNull();
    }

    [Test]
    public async Task MovedTo_NoPayments_IsNull()
    {
        // Act and assert
        await Assert.That(ForecastBills.MovedTo([])).IsNull();
    }

    private static BankTransaction Paid(DateTime occurredAt) =>
        BankTransaction.Import(Current, new TransactionDetails(Guid.NewGuid().ToString(), "CARD PAYMENT",
            TransactionType.Debit, "DIRECT_DEBIT", -200m, "GBP", occurredAt, false, [], TransactionMetadata.None,
            false));
}
