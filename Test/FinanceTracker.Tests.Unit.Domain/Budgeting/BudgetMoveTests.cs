using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

[Category("Domain")]
public class BudgetMoveTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid Fun = Guid.NewGuid();
    private static readonly Guid Food = Guid.NewGuid();
    private static readonly BudgetMonth March = new(2026, 3);

    [Test]
    public async Task New_KeepsTheMonthByItsFirstDay()
    {
        // Act
        BudgetMove move = new(UserId, March, Fun, Food, 30m, "Food shop ran over");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(move.MonthStart).IsEqualTo(new DateOnly(2026, 3, 1));
            await Assert.That(move.Month).IsEqualTo(March);
            await Assert.That(move.Note).IsEqualTo("Food shop ran over");
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task New_NoNote_KeepsNone(string? note) =>
        await Assert.That(new BudgetMove(UserId, March, Fun, Food, 30m, note).Note).IsNull();

    [Test]
    public async Task New_TrimsTheNote() =>
        await Assert.That(new BudgetMove(UserId, March, Fun, Food, 30m, "  Ran over  ").Note).IsEqualTo("Ran over");

    [Test]
    public async Task New_TheSameBudget_IsRefused() =>
        await Assert.That(() => new BudgetMove(UserId, March, Fun, Fun, 30m, null))
            .Throws<DomainRuleException>();

    [Test]
    [Arguments(0)]
    [Arguments(-5)]
    public async Task New_NothingToMove_IsRefused(int amount) =>
        await Assert.That(() => new BudgetMove(UserId, March, Fun, Food, amount, null))
            .Throws<DomainRuleException>();

    [Test]
    public async Task New_ANoteTooLong_IsRefused() =>
        await Assert.That(() =>
                new BudgetMove(UserId, March, Fun, Food, 30m, new string('a', BudgetMove.MostNoteLength + 1)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task ChangeTo_GivesOneWhatItTakesFromTheOther()
    {
        // Arrange
        BudgetMove move = new(UserId, March, Fun, Food, 30m, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(move.ChangeTo(Food)).IsEqualTo(30m);
            await Assert.That(move.ChangeTo(Fun)).IsEqualTo(-30m);
            await Assert.That(move.ChangeTo(Guid.NewGuid())).IsEqualTo(0m);
        }
    }
}
