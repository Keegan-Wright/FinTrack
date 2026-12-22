using FinanceTracker.Domain.Dashboard;

namespace FinanceTracker.Tests.Unit.Domain.Dashboard;

[Category("Domain")]
public class DashboardLayoutTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task New_HasNoCards()
    {
        // Act
        DashboardLayout layout = new(UserId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(layout.Order).IsEmpty();
            await Assert.That(layout.Hidden).IsEmpty();
        }
    }

    [Test]
    public async Task Arrange_KeepsTheOrderAndHidden()
    {
        // Arrange
        DashboardLayout layout = new(UserId);

        // Act
        layout.Arrange(["Budgets", "Summary", "NetWorth"], ["NetWorth"]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(layout.Order).IsEquivalentTo(["Budgets", "Summary", "NetWorth"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(layout.Hidden).IsEquivalentTo(["NetWorth"]);
        }
    }

    [Test]
    public async Task Arrange_Again_ReplacesWhatWasThere()
    {
        // Arrange
        DashboardLayout layout = new(UserId);
        layout.Arrange(["Budgets", "Summary"], ["Summary"]);

        // Act
        layout.Arrange(["Summary", "Budgets"], []);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(layout.Order).IsEquivalentTo(["Summary", "Budgets"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(layout.Hidden).IsEmpty();
        }
    }

    [Test]
    public async Task Arrange_CardTwice_Throws() =>
        await Assert.That(() => new DashboardLayout(UserId).Arrange(["Budgets", "Budgets"], []))
            .Throws<ArgumentException>();

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public async Task Arrange_BlankCard_Throws(string card) =>
        await Assert.That(() => new DashboardLayout(UserId).Arrange([card], [])).Throws<ArgumentException>();

    [Test]
    public async Task Arrange_CardNameTooLong_Throws() =>
        await Assert.That(() =>
                new DashboardLayout(UserId).Arrange([new string('a', DashboardLayout.MaxCardLength + 1)], []))
            .Throws<ArgumentException>();

    [Test]
    public async Task Arrange_TooManyCards_Throws()
    {
        // Arrange
        string[] cards = Enumerable.Range(0, DashboardLayout.MostCards + 1).Select(static x => $"Card{x}").ToArray();

        // Act & Assert
        await Assert.That(() => new DashboardLayout(UserId).Arrange(cards, [])).Throws<ArgumentException>();
    }

    [Test]
    public async Task Arrange_HiddenNotInTheOrder_Throws() =>
        await Assert.That(() => new DashboardLayout(UserId).Arrange(["Budgets"], ["Summary"]))
            .Throws<ArgumentException>();
}
