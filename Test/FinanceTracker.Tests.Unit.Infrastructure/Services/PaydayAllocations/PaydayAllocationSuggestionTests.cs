using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Infrastructure.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

public class PaydayAllocationSuggestionTests
{
    private static readonly Guid Current = Guid.NewGuid();
    private static readonly Guid Saver = Guid.NewGuid();
    private static readonly Guid Card = Guid.NewGuid();

    [Test]
    public async Task Lines_BillsBudgetsDebtsThenGoals_WithWhatsLeftLast()
    {
        // Arrange
        Budget food = Budget("Food");
        Budget bills = Budget("Bills");
        Debt loan = Debt("Loan");
        SavingsGoal holiday = Goal("Holiday");

        // Act
        List<AllocationLine> lines = PaydayAllocationSuggestion.Lines(Current, [food, bills], [holiday], [], [loan],
            hasBills: true, static _ => true);

        // Assert
        await Assert.That(lines.Select(static x => (x.Kind, x.TargetId))).IsEquivalentTo(
        [
            (AllocationLineKind.Bills, (Guid?)null), (AllocationLineKind.Budget, bills.Id),
            (AllocationLineKind.Budget, food.Id), (AllocationLineKind.Debt, loan.Id),
            (AllocationLineKind.SavingsGoal, holiday.Id), (AllocationLineKind.Remainder, null)
        ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Lines_LeavesOutWhatOnlyTheUserCanShare()
    {
        // Arrange, someone else's budget, a household one, a reached goal, one with nothing put in, a paid debt
        List<Budget> budgets =
        [
            new() { Id = Guid.NewGuid(), Name = "Theirs", SharedBy = "Sam Taylor" },
            new() { Id = Guid.NewGuid(), Name = "House", IsHousehold = true }
        ];

        List<SavingsGoal> goals =
        [
            new() { Id = Guid.NewGuid(), Name = "Reached", MonthlyContribution = 100m, Target = 500m, Saved = 500m },
            new() { Id = Guid.NewGuid(), Name = "Idle", MonthlyContribution = 0m }
        ];

        List<Debt> debts = [Debt("Paid", owed: 0m)];

        // Act
        List<AllocationLine> lines = PaydayAllocationSuggestion.Lines(Current, budgets, goals, [], debts,
            hasBills: false, static _ => true);

        // Assert
        await Assert.That(lines.Select(static x => x.Kind)).IsEquivalentTo([AllocationLineKind.Remainder]);
    }

    [Test]
    public async Task Lines_SomethingOnAnotherAccount_MovesTheMoneyThere()
    {
        // Arrange
        Budget fun = new() { Id = Guid.NewGuid(), Name = "Fun", AccountIds = [Saver] };
        SavingsGoal onCurrent = Goal("Rainy day", Current);
        Debt card = Debt("Card", accountId: Card);

        // Act
        List<AllocationLine> lines = PaydayAllocationSuggestion.Lines(Current, [fun], [onCurrent], [], [card],
            hasBills: false, static id => id != Card);

        // Assert, the card isn't one they see, and the goal's already where the money arrives
        await Assert.That(lines.Select(static x => (x.Destination, x.DestinationAccountId))).IsEquivalentTo(
        [
            (AllocationDestination.Account, (Guid?)Saver), (AllocationDestination.StaysInAccount, null),
            (AllocationDestination.StaysInAccount, null), (AllocationDestination.StaysInAccount, null)
        ], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Lines_GoalSavingForATripStillToStart_IsIncludedWithoutAMonthlyAmount()
    {
        // Arrange
        SavingsGoal fund = new() { Id = Guid.NewGuid(), Name = "Trip fund", MonthlyContribution = 0m };
        OneOffBudgetStatus trip = new()
        {
            Name = "Trip away", State = OneOffBudgetState.Upcoming, SavingsGoalId = fund.Id, SetAsidePerMonth = 200m
        };

        // Act
        List<AllocationLine> lines = PaydayAllocationSuggestion.Lines(Current, [], [fund], [trip], [],
            hasBills: false, static _ => true);

        // Assert
        await Assert.That(lines[0].TargetId).IsEqualTo(fund.Id);
    }

    private static Budget Budget(string name) => new() { Id = Guid.NewGuid(), Name = name };

    private static SavingsGoal Goal(string name, Guid? accountId = null) => new()
    {
        Id = Guid.NewGuid(), Name = name, MonthlyContribution = 150m, Target = 1_000m, AccountId = accountId
    };

    private static Debt Debt(string name, decimal owed = 1_500m, Guid? accountId = null) => new()
    {
        Id = Guid.NewGuid(), Name = name, MonthlyPayment = 200m, Owed = owed, AccountId = accountId,
        Forecast = new DebtForecast()
    };
}
