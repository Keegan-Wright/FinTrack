using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.SavingsGoals;
using static FinanceTracker.Tests.Unit.Domain.Budgeting.OneOffBudgetFixtures;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

[Category("Domain")]
public class OneOffBudgetTests
{
    [Test]
    public async Task New_IsAOneOffWithNothingMonthly()
    {
        // Act
        Budget trip = Trip();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(trip.IsOneOff).IsTrue();
            await Assert.That(trip.OneOff!.Total).IsEqualTo(1500m);
            await Assert.That(trip.Limits).IsEmpty();
            await Assert.That(trip.LimitFor(new BudgetMonth(2026, 6))).IsNull();
            await Assert.That(trip.RolloverMode).IsEqualTo(RolloverMode.None);
        }
    }

    [Test]
    public async Task MonthlyChanges_OnAOneOff_AreRefused()
    {
        // Arrange
        Budget trip = Trip();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(() => trip.ChangeLimit(100m, new BudgetMonth(2026, 6))).Throws<DomainRuleException>();
            await Assert.That(() => trip.ChangeRolloverMode(RolloverMode.CarryBoth)).Throws<DomainRuleException>();
            await Assert.That(() => trip.FirstMonth).Throws<InvalidOperationException>();
        }
    }

    [Test]
    public async Task ChangeOneOff_OnAMonthlyBudget_IsRefused()
    {
        // Arrange
        Budget monthly = new(UserId, "Eating out", [EatingOut.Id], [], 200m, new BudgetMonth(2026, 6),
            RolloverMode.None);

        // Act & Assert
        await Assert.That(() => monthly.ChangeOneOff(TripDetails())).Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangeOneOff_ChangesItsDaysAndTotal()
    {
        // Arrange
        Budget trip = Trip();

        // Act
        trip.ChangeOneOff(TripDetails(total: 1650m));

        // Assert
        await Assert.That(trip.OneOff!.Total).IsEqualTo(1650m);
    }

    [Test]
    public async Task Details_EndingBeforeItStarts_AreRefused()
    {
        // Act & Assert
        await Assert.That(() => new OneOffBudgetDetails(EndsOn, StartsOn, EndsOn, 100m, false))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task Details_CountingFromAfterItStarts_AreRefused()
    {
        // Act & Assert
        await Assert.That(() => new OneOffBudgetDetails(StartsOn, EndsOn, StartsOn.AddDays(1), 100m, false))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task Details_ANegativeTotal_IsRefused()
    {
        // Act & Assert
        await Assert.That(() => new OneOffBudgetDetails(StartsOn, EndsOn, StartsOn, -1m, false))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task CountsOn_FromTheDayItCountsFromToItsLastDay()
    {
        // Arrange
        Budget trip = Trip(countsFrom: StartsOn.AddDays(-30));

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(trip.CountsOn(StartsOn.AddDays(-31))).IsFalse();
            await Assert.That(trip.CountsOn(StartsOn.AddDays(-30))).IsTrue();
            await Assert.That(trip.CountsOn(EndsOn)).IsTrue();
            await Assert.That(trip.CountsOn(EndsOn.AddDays(1))).IsFalse();
        }
    }

    [Test]
    public async Task LinkSavingsGoal_TheirOwnGoal_IsSavedUpForInIt()
    {
        // Arrange
        Budget trip = Trip();
        SavingsGoal goal = new(UserId, "Spain fund", 0m, 100m, 1500m, null);

        // Act
        trip.LinkSavingsGoal(goal, StartsOn.AddDays(-60));

        // Assert
        await Assert.That(trip.SavingsGoalId).IsEqualTo(goal.Id);
    }

    [Test]
    public async Task LinkSavingsGoal_StillToStart_AimsTheGoalAtItsTotalByItsFirstDay()
    {
        // Arrange
        Budget trip = Trip();
        SavingsGoal goal = new(UserId, "Trip fund", 0m, 100m, 200m, null);

        // Act
        trip.LinkSavingsGoal(goal, StartsOn.AddDays(-1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(goal.Target).IsEqualTo(trip.OneOff!.Total);
            await Assert.That(goal.TargetDate).IsEqualTo(StartsOn.ToDateTime(TimeOnly.MinValue));
        }
    }

    [Test]
    public async Task LinkSavingsGoal_AlreadyStarted_LeavesTheGoalsTarget()
    {
        // Arrange
        SavingsGoal goal = new(UserId, "Trip fund", 0m, 100m, 200m, null);

        // Act
        Trip().LinkSavingsGoal(goal, StartsOn);

        // Assert
        await Assert.That(goal.Target).IsEqualTo(200m);
    }

    [Test]
    public async Task LinkSavingsGoal_SomeoneElsesGoal_IsRefused()
    {
        // Arrange
        Budget trip = Trip();
        SavingsGoal theirs = new(Guid.NewGuid(), "Their fund", 0m, 100m, 1500m, null);

        // Act & Assert
        await Assert.That(() => trip.LinkSavingsGoal(theirs, StartsOn.AddDays(-60))).Throws<DomainRuleException>();
    }

    [Test]
    public async Task LinkSavingsGoal_OnAMonthlyBudget_IsRefused()
    {
        // Arrange
        Budget monthly = new(UserId, "Eating out", [EatingOut.Id], [], 200m, new BudgetMonth(2026, 6),
            RolloverMode.None);

        SavingsGoal goal = new(UserId, "Fund", 0m, 100m, 1500m, null);

        // Act & Assert
        await Assert.That(() => monthly.LinkSavingsGoal(goal, StartsOn.AddDays(-60))).Throws<DomainRuleException>();
    }
}
