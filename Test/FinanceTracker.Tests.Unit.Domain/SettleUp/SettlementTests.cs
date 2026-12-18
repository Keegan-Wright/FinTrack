using FinanceTracker.Domain.SettleUp;

namespace FinanceTracker.Tests.Unit.Domain.SettleUp;

[Category("Domain")]
public class SettlementTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 1);

    [Test]
    public async Task New_KeepsWhatWasPaid()
    {
        // Arrange
        Guid memberId = Guid.NewGuid();
        Guid transactionId = Guid.NewGuid();

        // Act
        Settlement settlement = new(UserId, memberId, SettlementDirection.TheyPaid, 20m, Day, transactionId,
            "Cash", automatic: true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settlement.HouseholdMemberId).IsEqualTo(memberId);
            await Assert.That(settlement.Direction).IsEqualTo(SettlementDirection.TheyPaid);
            await Assert.That(settlement.Amount).IsEqualTo(20m);
            await Assert.That(settlement.SettledOn).IsEqualTo(Day);
            await Assert.That(settlement.TransactionId).IsEqualTo(transactionId);
            await Assert.That(settlement.Note).IsEqualTo("Cash");
            await Assert.That(settlement.Automatic).IsTrue();
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(-5)]
    public void New_NothingPaid_Throws(int amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = new Settlement(UserId, Guid.NewGuid(), SettlementDirection.TheyPaid, amount, Day, null, null, false));
    }

    [Test]
    public void New_ALongNote_Throws()
    {
        string note = new('x', Settlement.MaxNoteLength + 1);

        Assert.Throws<ArgumentException>(() =>
            _ = new Settlement(UserId, Guid.NewGuid(), SettlementDirection.TheyPaid, 5m, Day, null, note, false));
    }

    [Test]
    public async Task ForgetPayment_LeavesTheSettlementWithoutIt()
    {
        // Arrange
        Settlement settlement = new(UserId, Guid.NewGuid(), SettlementDirection.TheyPaid, 20m, Day, Guid.NewGuid(),
            null, true);

        // Act
        settlement.ForgetPayment();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settlement.TransactionId).IsNull();
            await Assert.That(settlement.Amount).IsEqualTo(20m);
        }
    }
}
