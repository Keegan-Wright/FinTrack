using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Tests.Unit.Domain.PaydayAllocations;

[Category("Domain")]
public class PaydayAllocationCalculatorTests
{
    private static readonly AllocationBudget Food = new(Guid.NewGuid(), "Food", 350m, 0m);
    private static readonly AllocationBudget Fun = new(Guid.NewGuid(), "Fun", 150m, 40m);
    private static readonly AllocationBudget Overspent = new(Guid.NewGuid(), "Petrol", 100m, -25m);
    private static readonly AllocationGoal Holiday = new(Guid.NewGuid(), "Holiday", 150m, IsReached: false);
    private static readonly AllocationGoal Car = new(Guid.NewGuid(), "Car", 200m, IsReached: true);
    private static readonly AllocationDebt Loan = new(Guid.NewGuid(), "Loan", 120m, 80m);

    private static readonly AllocationTargets Targets = new(
        new Dictionary<Guid, AllocationBudget> { [Food.Id] = Food, [Fun.Id] = Fun, [Overspent.Id] = Overspent },
        new Dictionary<Guid, AllocationGoal> { [Holiday.Id] = Holiday, [Car.Id] = Car },
        new Dictionary<Guid, AllocationDebt> { [Loan.Id] = Loan },
        BillsDue: 812.40m);

    [Test]
    public async Task Allocate_EnoughForEveryLine_GivesEachWhatItAsksAndLeavesTheRest()
    {
        // Arrange
        AllocationLine[] lines = [Bills(), Budget(Food.Id), Goal(Holiday.Id)];

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(2_400m, lines, Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines.Select(static x => x.Given))
                .IsEquivalentTo([812.40m, 350m, 150m], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(result.Left).IsEqualTo(1_087.60m);
            await Assert.That(result.ShortBy).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Allocate_NotEnough_FillsTheFirstLinesFirst()
    {
        // Arrange
        AllocationLine[] lines = [Budget(Food.Id), Goal(Holiday.Id), Bills()];

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(400m, lines, Targets);

        // Assert, food in full, the goal gets the last 50 and the bills nothing
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines.Select(static x => x.Given))
                .IsEquivalentTo([350m, 50m, 0m], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(result.Lines[1].ShortBy).IsEqualTo(100m);
            await Assert.That(result.ShortBy).IsEqualTo(912.40m);
            await Assert.That(result.Left).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Allocate_Remainder_TakesWhatsLeftWhereverItSits()
    {
        // Arrange, the remainder listed first still fills last
        AllocationLine remainder = Line(AllocationLineKind.Remainder);
        AllocationLine[] lines = [remainder, Budget(Food.Id)];

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, lines, Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Line).IsEqualTo(remainder);
            await Assert.That(result.Lines[0].Given).IsEqualTo(650m);
            await Assert.That(result.Left).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Allocate_BudgetWithMoneyCarriedIn_AsksForTheLimitLessIt()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Budget(Fun.Id)], Targets);

        // Assert, 40 of the 150 is already there
        await Assert.That(result.Lines[0].Asked).IsEqualTo(110m);
    }

    [Test]
    public async Task Allocate_BudgetAskingForItsFullLimit_IgnoresWhatsCarriedIn()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m,
            [Budget(Fun.Id) with { FullLimit = true }], Targets);

        // Assert
        await Assert.That(result.Lines[0].Asked).IsEqualTo(150m);
    }

    [Test]
    public async Task Allocate_BudgetOverspentLastMonth_AsksForTheOverspendToo()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Budget(Overspent.Id)], Targets);

        // Assert
        await Assert.That(result.Lines[0].Asked).IsEqualTo(125m);
    }

    [Test]
    public async Task Allocate_BudgetCarryingInMoreThanItsLimit_AsksNothing()
    {
        // Arrange
        AllocationBudget flush = new(Guid.NewGuid(), "Gifts", 50m, 80m);

        AllocationTargets targets = Targets with
        {
            Budgets = new Dictionary<Guid, AllocationBudget> { [flush.Id] = flush }
        };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Budget(flush.Id)], targets);

        // Assert
        await Assert.That(result.Lines[0].Asked).IsEqualTo(0m);
    }

    [Test]
    public async Task Allocate_HouseholdBudgetShare_AsksForItsPercentOfTheBudget()
    {
        // Arrange, half the food budget
        AllocationLine half = Budget(Food.Id) with { Amount = AllocationAmount.Percent, Value = 50m };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [half], Targets);

        // Assert
        await Assert.That(result.Lines[0].Asked).IsEqualTo(175m);
    }

    [Test]
    public async Task Allocate_ElsewhereByPercent_IsAShareOfTheWholeAmountToThePenny()
    {
        // Arrange
        AllocationLine pension = Line(AllocationLineKind.Elsewhere) with
        {
            Name = "Pension top-up", Amount = AllocationAmount.Percent, Value = 5m
        };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(2_345.67m, [pension], Targets);

        // Assert, 117.2835 to the penny
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Asked).IsEqualTo(117.28m);
            await Assert.That(result.Lines[0].Name).IsEqualTo("Pension top-up");
        }
    }

    [Test]
    public async Task Allocate_FixedAmount_AsksForIt()
    {
        // Arrange
        AllocationLine investments = Line(AllocationLineKind.Elsewhere) with
        {
            Name = "Investments", Amount = AllocationAmount.Fixed, Value = 200m
        };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [investments], Targets);

        // Assert
        await Assert.That(result.Lines[0].Given).IsEqualTo(200m);
    }

    [Test]
    public async Task Allocate_GoalReached_AsksNothing()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Goal(Car.Id)], Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Asked).IsEqualTo(0m);
            await Assert.That(result.Lines[0].IsMissing).IsFalse();
        }
    }

    [Test]
    [Arguments(250)]
    [Arguments(0)]
    public async Task Allocate_GoalSavingForAOneOffBudget_AsksWhatThatNeedsInsteadOfItsOwnAmount(decimal setAside)
    {
        // Arrange
        AllocationGoal fund = new(Guid.NewGuid(), "Trip fund", 50m, IsReached: false, setAside);

        AllocationTargets targets = Targets with
        {
            Goals = new Dictionary<Guid, AllocationGoal> { [fund.Id] = fund }
        };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Goal(fund.Id)], targets);

        // Assert
        await Assert.That(result.Lines[0].Asked).IsEqualTo(setAside);
    }

    [Test]
    public async Task Allocate_DebtNearlyPaid_AsksNoMoreThanOwed()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m,
            [Line(AllocationLineKind.Debt) with { TargetId = Loan.Id }], Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Asked).IsEqualTo(80m);
            await Assert.That(result.Lines[0].Name).IsEqualTo("Loan");
        }
    }

    [Test]
    public async Task Allocate_BudgetGone_IsMissingAndAsksNothing()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, [Budget(Guid.NewGuid())], Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].IsMissing).IsTrue();
            await Assert.That(result.Lines[0].Asked).IsEqualTo(0m);
            await Assert.That(result.Left).IsEqualTo(1_000m);
        }
    }

    [Test]
    public async Task Allocate_NothingYet_GivesNothingAndSaysHowShort()
    {
        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(0m, [Budget(Food.Id)], Targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Given).IsEqualTo(0m);
            await Assert.That(result.ShortBy).IsEqualTo(350m);
        }
    }

    [Test]
    public async Task Allocate_AmountThisMonth_AsksForThatInstead()
    {
        // Arrange, food set to 200 for this payday alone
        AllocationLine food = Budget(Food.Id);
        AllocationLine[] lines = [food, Goal(Holiday.Id)];
        Dictionary<Guid, decimal> thisMonth = new() { [food.Id] = 200m };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m, lines, Targets, thisMonth);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Asked).IsEqualTo(200m);
            await Assert.That(result.Lines[0].Name).IsEqualTo("Food");
            await Assert.That(result.Left).IsEqualTo(650m);
        }
    }

    [Test]
    public async Task Allocate_YearlyCosts_AsksWhatToPutAsideAMonth()
    {
        // Arrange
        AllocationTargets targets = Targets with { YearlyCostsSetAside = 58.25m };

        // Act
        AllocationResult result = PaydayAllocationCalculator.Allocate(1_000m,
            [Line(AllocationLineKind.YearlyCosts)], targets);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Lines[0].Asked).IsEqualTo(58.25m);
            await Assert.That(result.Lines[0].Name).IsNull();
            await Assert.That(result.Left).IsEqualTo(941.75m);
        }
    }

    private static AllocationLine Budget(Guid budgetId) =>
        Line(AllocationLineKind.Budget) with { TargetId = budgetId };

    private static AllocationLine Goal(Guid goalId) =>
        Line(AllocationLineKind.SavingsGoal) with { TargetId = goalId };

    private static AllocationLine Bills() => Line(AllocationLineKind.Bills);

    private static AllocationLine Line(AllocationLineKind kind) => new(Guid.NewGuid(), kind, TargetId: null,
        Name: null, AllocationDestination.StaysInAccount, DestinationAccountId: null, AllocationAmount.Suggested,
        Value: null, FullLimit: false);
}
