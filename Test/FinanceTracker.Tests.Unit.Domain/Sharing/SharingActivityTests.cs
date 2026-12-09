using FinanceTracker.Domain.Sharing;

namespace FinanceTracker.Tests.Unit.Domain.Sharing;

[Category("Domain")]
public class SharingActivityTests
{
    private static readonly DateTime At = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task New_KeepsWhoChangedWhatOfWhose()
    {
        // Arrange
        Guid ownerId = Guid.NewGuid();
        Guid actorId = Guid.NewGuid();
        Guid budgetId = Guid.NewGuid();

        // Act
        SharingActivity activity = new(ownerId, actorId, SharedThing.Budget, budgetId, SharedChange.Changed, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(activity.UserId).IsEqualTo(ownerId);
            await Assert.That(activity.ActorId).IsEqualTo(actorId);
            await Assert.That(activity.Thing).IsEqualTo(SharedThing.Budget);
            await Assert.That(activity.ThingId).IsEqualTo(budgetId);
            await Assert.That(activity.Change).IsEqualTo(SharedChange.Changed);
            await Assert.That(activity.At).IsEqualTo(At);
        }
    }

    [Test]
    public void New_TheOwnerChangingTheirOwn_Throws()
    {
        Guid ownerId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            _ = new SharingActivity(ownerId, ownerId, SharedThing.Budget, Guid.NewGuid(), SharedChange.Changed, At));
    }
}
