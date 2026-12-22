using FinanceTracker.Domain.SettleUp;

namespace FinanceTracker.Tests.Unit.Domain.SettleUp;

[Category("Domain")]
public class SettleUpBookTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    [Test]
    public async Task Balance_AddsWhatTheyOwe_AndTakesOffWhatTheUserOwesAndWhatsPaid()
    {
        // Arrange
        SettleUpEntry[] entries =
        [
            Entry(SettleUpEntryKind.YouShared, 50m),
            Entry(SettleUpEntryKind.TheyShared, 12m),
            Entry(SettleUpEntryKind.TheyPaid, 20m),
            Entry(SettleUpEntryKind.YouPaid, 2m)
        ];

        // Act
        decimal balance = SettleUpBook.Balance(entries);

        // Assert
        await Assert.That(balance).IsEqualTo(20m);
    }

    [Test]
    public async Task Mirrored_IsTheSameEntryFromTheOtherSide_WithoutTheirTransaction()
    {
        // Arrange
        SettleUpEntry entry = Entry(SettleUpEntryKind.YouShared, 30m) with { TransactionId = Guid.NewGuid() };

        // Act
        SettleUpEntry mirrored = entry.Mirrored();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(mirrored.Kind).IsEqualTo(SettleUpEntryKind.TheyShared);
            await Assert.That(mirrored.Effect).IsEqualTo(-entry.Effect);
            await Assert.That(mirrored.TransactionId).IsNull();
            await Assert.That(mirrored.FromTheirSide).IsTrue();
        }
    }

    [Test]
    public async Task Offers_WhenTheyOwe_AreTheirPaymentsIn_OldestFirst()
    {
        // Arrange
        SettleUpEntry[] owed = [Entry(SettleUpEntryKind.YouShared, 40m)];
        SettlementPayment later = Payment(20m, Day.AddDays(3), SettlementDirection.TheyPaid);
        SettlementPayment earlier = Payment(15m, Day, SettlementDirection.TheyPaid);
        SettlementPayment paidOut = Payment(15m, Day, SettlementDirection.YouPaid);

        // Act
        IReadOnlyList<SettlementPayment> offers = SettleUpBook.Offers(owed, [later, paidOut, earlier], linked: false);

        // Assert
        await Assert.That(offers).IsEquivalentTo([earlier, later], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Offers_MoreThanWhatsOwed_AreNotOffered()
    {
        SettleUpEntry[] owed = [Entry(SettleUpEntryKind.YouShared, 12.99m)];

        IReadOnlyList<SettlementPayment> offers =
            SettleUpBook.Offers(owed, [Payment(350m, Day, SettlementDirection.TheyPaid)], linked: false);

        await Assert.That(offers).IsEmpty();
    }

    [Test]
    public async Task Offers_BeforeItWasOwed_AreNotOffered()
    {
        SettleUpEntry[] owed = [Entry(SettleUpEntryKind.YouShared, 20m)];

        IReadOnlyList<SettlementPayment> offers =
            SettleUpBook.Offers(owed, [Payment(10m, Day.AddDays(-1), SettlementDirection.TheyPaid)], linked: false);

        await Assert.That(offers).IsEmpty();
    }

    [Test]
    public async Task Offers_AfterBeingSquare_OnlyFromWhatsOwedSince()
    {
        // Arrange, owed, paid back, then owed again on the 10th
        SettleUpEntry[] entries =
        [
            Entry(SettleUpEntryKind.YouShared, 20m),
            Entry(SettleUpEntryKind.TheyPaid, 20m, Day.AddDays(2)),
            Entry(SettleUpEntryKind.YouShared, 30m, Day.AddDays(9))
        ];

        SettlementPayment before = Payment(10m, Day.AddDays(5), SettlementDirection.TheyPaid);
        SettlementPayment after = Payment(10m, Day.AddDays(9), SettlementDirection.TheyPaid);

        // Act
        IReadOnlyList<SettlementPayment> offers = SettleUpBook.Offers(entries, [before, after], linked: false);

        // Assert
        await Assert.That(offers).IsEquivalentTo([after]);
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(true, 0)]
    public async Task Offers_WhenTheUserOwes_AreTheirPaymentsOut_UnlessTheOtherSideRecordsIt(bool linked,
        int expected)
    {
        // Arrange
        SettleUpEntry[] owed = [Entry(SettleUpEntryKind.TheyShared, 10m)];
        SettlementPayment paid = Payment(10m, Day, SettlementDirection.YouPaid);

        // Act
        IReadOnlyList<SettlementPayment> offers = SettleUpBook.Offers(owed, [paid], linked);

        // Assert
        await Assert.That(offers.Count).IsEqualTo(expected);
    }

    [Test]
    public async Task Offers_WhenSquare_AreNone()
    {
        IReadOnlyList<SettlementPayment> offers =
            SettleUpBook.Offers([], [Payment(10m, Day, SettlementDirection.TheyPaid)], linked: false);

        await Assert.That(offers).IsEmpty();
    }

    [Test]
    public async Task ExactMatch_IsTheFirstForExactlyWhatsOwed()
    {
        // Arrange
        SettlementPayment part = Payment(10m, Day, SettlementDirection.TheyPaid);
        SettlementPayment exact = Payment(25m, Day.AddDays(1), SettlementDirection.TheyPaid);

        // Act
        SettlementPayment? match = SettleUpBook.ExactMatch(25m, [part, exact]);

        // Assert
        await Assert.That(match).IsEqualTo(exact);
    }

    [Test]
    public async Task ExactMatch_WithoutOneForWhatsOwed_IsNone()
    {
        SettlementPayment? match =
            SettleUpBook.ExactMatch(-25m, [Payment(10m, Day, SettlementDirection.YouPaid)]);

        await Assert.That(match).IsNull();
    }

    private static SettleUpEntry Entry(SettleUpEntryKind kind, decimal amount, DateOnly? on = null) =>
        new(kind, amount, on ?? Day, null, null, null, null, false);

    private static SettlementPayment Payment(decimal amount, DateOnly on, SettlementDirection direction) =>
        new(Guid.NewGuid(), amount, on, "SAM SMITH", direction);
}
