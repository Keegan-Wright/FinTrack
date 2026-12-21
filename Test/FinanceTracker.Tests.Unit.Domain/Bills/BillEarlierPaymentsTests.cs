using FinanceTracker.Domain.Bills;

namespace FinanceTracker.Tests.Unit.Domain.Bills;

[Category("Domain")]
public class BillEarlierPaymentsTests
{
    [Test]
    public async Task Find_FollowsThePriceBackFromWhenTheBillStarted()
    {
        // Arrange, each is within half of the next but the first isn't within half of the last
        UnlinkedPayment[] payments =
        [
            Payment(2026, 1, 10, 10m), Payment(2026, 2, 10, 14m), Payment(2026, 3, 11, 20m), Payment(2026, 4, 10, 30m)
        ];

        // Act
        IReadOnlyList<UnlinkedPayment> found = BillEarlierPayments.Find(Monthly(40m), payments);

        // Assert
        await Assert.That(found.Select(static x => x.Paid)).IsEquivalentTo([30m, 20m, 14m, 10m],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Find_TwoNearADueDate_TakesTheOneClosestInPrice()
    {
        // Act
        IReadOnlyList<UnlinkedPayment> found = BillEarlierPayments.Find(Monthly(20m),
            [Payment(2026, 4, 10, 27m), Payment(2026, 4, 12, 19m)]);

        // Assert
        await Assert.That(found.Single().Paid).IsEqualTo(19m);
    }

    [Test]
    public async Task Find_OffScheduleOrFarFromThePrice_IsLeftOut()
    {
        // Act
        IReadOnlyList<UnlinkedPayment> found = BillEarlierPayments.Find(Monthly(20m),
            [Payment(2026, 4, 25, 20m), Payment(2026, 3, 10, 200m)]);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    [Test]
    public async Task Find_SinceTheBillStarted_IsLeftToTheMatcher()
    {
        // Act
        IReadOnlyList<UnlinkedPayment> found = BillEarlierPayments.Find(Monthly(20m),
            [Payment(2026, 5, 10, 20m), Payment(2026, 6, 10, 20m)]);

        // Assert
        await Assert.That(found).IsEmpty();
    }

    private static Bill Monthly(decimal amount) => new(Guid.NewGuid(), Guid.NewGuid(), "Phone", "PHONE CO",
        BillFrequency.Monthly, amount, new DateOnly(2026, 5, 10), BillSource.Manual);

    private static UnlinkedPayment Payment(int year, int month, int day, decimal paid) =>
        new(Guid.NewGuid(), new DateOnly(year, month, day), paid);
}
