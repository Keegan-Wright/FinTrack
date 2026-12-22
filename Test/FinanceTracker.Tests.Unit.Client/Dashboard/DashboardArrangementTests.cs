using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Dashboard;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class DashboardArrangementTests
{
    [Test]
    public async Task Catalogue_HasEveryCardOnce() =>
        await Assert.That(DashboardCardCatalogue.All.Select(static x => x.Card))
            .IsEquivalentTo(Enum.GetValues<DashboardCard>(), CollectionOrdering.Matching);

    [Test]
    public async Task Parts_EveryCardHasSome_AndThoseFollowingTheRangeAreUsed()
    {
        // Act
        List<DashboardCard> withoutParts = Enum.GetValues<DashboardCard>()
            .Where(static x => DashboardParts.For(x).Count == 0)
            .ToList();

        HashSet<DashboardPart> used = DashboardParts.For(Enum.GetValues<DashboardCard>());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(withoutParts).IsEmpty();
            await Assert.That(used).IsEquivalentTo(Enum.GetValues<DashboardPart>());
            await Assert.That(DashboardParts.FollowTheRange.All(used.Contains)).IsTrue();
        }
    }

    [Test]
    public async Task From_NothingSaved_IsTheDefault()
    {
        // Act
        DashboardArrangement arrangement = DashboardArrangement.From(new DashboardCards());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(arrangement.IsDefault).IsTrue();

            await Assert.That(arrangement.Order).IsEquivalentTo(Enum.GetValues<DashboardCard>(),
                CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task From_SomePlaced_PutsTheRestAfter_Shown()
    {
        // Act
        DashboardArrangement arrangement = DashboardArrangement.From(new DashboardCards
        {
            Order = [DashboardCard.Budgets, DashboardCard.Summary],
            Hidden = [DashboardCard.Summary]
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(arrangement.Order.Take(3)).IsEquivalentTo(
                [DashboardCard.Budgets, DashboardCard.Summary, DashboardCard.SafeToSpend], CollectionOrdering.Matching);

            await Assert.That(arrangement.Order.Count).IsEqualTo(Enum.GetValues<DashboardCard>().Length);
            await Assert.That(arrangement.IsShown(DashboardCard.Summary)).IsFalse();
            await Assert.That(arrangement.IsShown(DashboardCard.SafeToSpend)).IsTrue();
            await Assert.That(arrangement.IsDefault).IsFalse();
        }
    }

    [Test]
    public async Task Move_PutsTheCardThere_KeptWithinTheList()
    {
        // Arrange
        DashboardArrangement arrangement = DashboardArrangement.From(new DashboardCards());

        // Act
        arrangement.Move(DashboardCard.Budgets, 0);
        arrangement.Move(DashboardCard.Summary, 99);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(arrangement.Order[0]).IsEqualTo(DashboardCard.Budgets);
            await Assert.That(arrangement.Order[^1]).IsEqualTo(DashboardCard.Summary);
        }
    }

    [Test]
    public async Task ShowAndCopy_LeaveTheOriginalAlone_AndSaveInOrder()
    {
        // Arrange
        DashboardArrangement original = DashboardArrangement.From(new DashboardCards());
        DashboardArrangement copy = original.Copy();

        // Act
        copy.Show(DashboardCard.SavingsGoals, false);
        copy.Show(DashboardCard.Summary, false);
        DashboardCards saved = copy.ToCards();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(original.IsDefault).IsTrue();

            await Assert.That(saved.Hidden).IsEquivalentTo([DashboardCard.Summary, DashboardCard.SavingsGoals],
                CollectionOrdering.Matching);

            await Assert.That(copy.Shown).DoesNotContain(DashboardCard.Summary);
        }
    }
}
