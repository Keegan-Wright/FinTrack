using FinanceTracker.Domain.Bills;

namespace FinanceTracker.Tests.Unit.Domain.Bills;

[Category("Domain")]
public class BillPriceHistoryTests
{
    [Test]
    public async Task FromPayments_Steady_FindsNoChanges()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes = BillPriceHistory.FromPayments(Monthly(10.99m, 10.99m, 10.99m, 11.20m),
            5);

        // Assert, 11.20 is within 5% of 10.99
        await Assert.That(changes).IsEmpty();
    }

    [Test]
    public async Task FromPayments_ChangeThatStays_FindsItOnTheDayItWasFirstPaid()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes =
            BillPriceHistory.FromPayments(Monthly(10.99m, 10.99m, 12.99m, 12.99m, 12.99m), 5);

        // Assert
        BillPriceChange change = changes.Single();

        using (Assert.Multiple())
        {
            await Assert.That(change.On).IsEqualTo(new DateOnly(2026, 3, 1));
            await Assert.That(change.From).IsEqualTo(10.99m);
            await Assert.That(change.To).IsEqualTo(12.99m);
            await Assert.That(change.FromPastPayments).IsTrue();
        }
    }

    [Test]
    public async Task FromPayments_OneOffOddPayment_IsNotAChange()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes =
            BillPriceHistory.FromPayments(Monthly(10.99m, 10.99m, 25m, 10.99m, 10.99m, 10.99m), 5);

        // Assert
        await Assert.That(changes).IsEmpty();
    }

    [Test]
    public async Task FromPayments_ChangedOnlyOnTheLastPayment_LeavesItForTheSync()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes =
            BillPriceHistory.FromPayments(Monthly(10.99m, 10.99m, 10.99m, 12.99m), 5);

        // Assert
        await Assert.That(changes).IsEmpty();
    }

    [Test]
    public async Task FromPayments_TwoChanges_FindsBothInOrder()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes = BillPriceHistory.FromPayments(
            Monthly(8.99m, 8.99m, 8.99m, 10.99m, 10.99m, 10.99m, 12.99m, 12.99m, 12.99m, 12.99m), 5);

        // Assert
        await Assert.That(changes.Select(static x => x.To)).IsEquivalentTo([10.99m, 12.99m],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task FromPayments_VaryingEveryTime_FindsNoChanges()
    {
        // Act, energy
        IReadOnlyList<BillPriceChange> changes =
            BillPriceHistory.FromPayments(Monthly(82m, 95m, 120m, 140m, 110m, 90m), 5);

        // Assert
        await Assert.That(changes).IsEmpty();
    }

    [Test]
    public async Task FromPayments_TooFew_FindsNoChanges()
    {
        // Act
        IReadOnlyList<BillPriceChange> changes = BillPriceHistory.FromPayments(Monthly(10.99m, 12.99m), 5);

        // Assert
        await Assert.That(changes).IsEmpty();
    }

    [Test]
    public async Task FromPayments_OutOfOrder_SortsThemFirst()
    {
        // Arrange
        List<(DateOnly On, decimal Paid)> payments = [.. Monthly(10.99m, 10.99m, 12.99m, 12.99m)];
        payments.Reverse();

        // Act
        IReadOnlyList<BillPriceChange> changes = BillPriceHistory.FromPayments(payments, 5);

        // Assert
        await Assert.That(changes.Single().To).IsEqualTo(12.99m);
    }

    /// <summary>
    /// One payment on the 1st of each month from January 2026.
    /// </summary>
    [Test]
    public async Task PriceOn_SmallRise_IsTheLastAmountPaid()
    {
        // Act, 3% is within the tolerance but is still what it costs now
        decimal? price = BillPriceHistory.PriceOn(Monthly(100m, 100m, 103m, 103m), new DateOnly(2026, 4, 30), 5);

        // Assert
        await Assert.That(price).IsEqualTo(103m);
    }

    [Test]
    public async Task PriceOn_OneOffOddPayment_IsThePriceBefore()
    {
        // Act
        decimal? price = BillPriceHistory.PriceOn(Monthly(10m, 10m, 25m, 10m), new DateOnly(2026, 3, 31), 5);

        // Assert
        await Assert.That(price).IsEqualTo(10m);
    }

    [Test]
    public async Task PriceOn_BeforeTheFirstPayment_IsNone()
    {
        // Act
        decimal? price = BillPriceHistory.PriceOn(Monthly(10m), new DateOnly(2025, 12, 31), 5);

        // Assert
        await Assert.That(price).IsNull();
    }

    [Test]
    [Arguments(new[] { 80.0, 120.0, 95.0, 140.0 }, true)]
    [Arguments(new[] { 10.0, 10.0, 12.0, 12.0 }, false)]
    [Arguments(new[] { 300.0, 350.0 }, false)]
    public async Task VariesWithUse_WhenMostPaymentsDiffer(double[] paid, bool expected)
    {
        // Act
        bool varies = BillPriceHistory.VariesWithUse(Monthly([.. paid.Select(static x => (decimal)x)]), 5);

        // Assert
        await Assert.That(varies).IsEqualTo(expected);
    }

    private static IEnumerable<(DateOnly On, decimal Paid)> Monthly(params decimal[] amounts) =>
        amounts.Select(static (amount, index) => (new DateOnly(2026, 1, 1).AddMonths(index), amount));
}
