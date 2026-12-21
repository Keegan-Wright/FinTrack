using FinanceTracker.Contracts;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.YearlyCosts;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.YearlyCosts;

public class YearlyCostsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "other";
    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SetUpAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BillScenario.WithBill("insurance", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Car insurance", "INSURER", BillFrequency.Yearly, 640m,
                    new DateOnly(2026, 3, 21), BillSource.Manual)))
            .Do(s => s.BillScenario.WithBill("streaming", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Streaming", "STREAMCO", BillFrequency.Monthly, 10.99m,
                    new DateOnly(2026, 1, 1), BillSource.Manual)))
            .Do(s => s.CalendarEventScenario.WithEvent("licence", Username, static userId =>
            {
                CalendarEvent licence = new(userId, "TV licence", new DateOnly(2026, 2, 1), EventRecurrence.Yearly);
                licence.SetSavingsTarget(174.50m);
                return licence;
            }));

    [Test]
    public async Task GetYearlyCostsAsync_YearlyBillsAndEvents_WithWhatToPutAside()
    {
        // Act
        Contracts.YearlyCosts.YearlyCosts costs = await BuildSubject(Username).GetYearlyCostsAsync(CancellationToken);

        // Assert, 174.50 over 1 month and 640 over 3
        using (Assert.Multiple())
        {
            await Assert.That(costs.Costs.Select(static x => x.Name))
                .IsEquivalentTo(["TV licence", "Car insurance"], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(costs.Costs.All(static x => x.CanChange)).IsTrue();
            await Assert.That(costs.SetAsidePerMonth).IsEqualTo(174.50m + 213.33m);
        }
    }

    [Test]
    public async Task SetBillGoalAsync_NewGoal_MakesOneAimedAtTheNextPayment()
    {
        // Act
        Contracts.YearlyCosts.YearlyCosts costs = await BuildSubject(Username).SetBillGoalAsync(
            Scenario.BillMappings["insurance"], new SaveYearlyCostGoal { CreateSavingsGoal = true }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DomainSavingsGoal goal = await context.SavingsGoals.SingleAsync(CancellationToken);
        YearlyCost insurance = costs.Costs.Single(static x => x.Name == "Car insurance");

        using (Assert.Multiple())
        {
            await Assert.That(goal.Name).IsEqualTo("Car insurance");
            await Assert.That(goal.Target).IsEqualTo(640m);
            await Assert.That(goal.TargetDate).IsEqualTo(new DateTime(2027, 3, 21));
            await Assert.That(goal.MonthlyContribution).IsEqualTo(213.33m);
            await Assert.That(insurance.SavingsGoalId).IsEqualTo(goal.Id);
            await Assert.That(insurance.SavingsGoalName).IsEqualTo("Car insurance");
        }
    }

    [Test]
    public async Task SetBillGoalAsync_None_UnlinksTheGoal()
    {
        // Arrange
        YearlyCostsService subject = BuildSubject(Username);

        await subject.SetBillGoalAsync(Scenario.BillMappings["insurance"],
            new SaveYearlyCostGoal { CreateSavingsGoal = true }, CancellationToken);

        // Act
        Contracts.YearlyCosts.YearlyCosts costs = await subject.SetBillGoalAsync(Scenario.BillMappings["insurance"],
            new SaveYearlyCostGoal(), CancellationToken);

        // Assert
        await Assert.That(costs.Costs.Single(static x => x.Name == "Car insurance").SavingsGoalId).IsNull();
    }

    [Test]
    public async Task SetBillGoalAsync_SomeoneElsesBill_IsNotFound() =>
        await Assert.That(() => BuildSubject(OtherUsername).SetBillGoalAsync(Scenario.BillMappings["insurance"],
            new SaveYearlyCostGoal { CreateSavingsGoal = true }, CancellationToken)).Throws<NotFoundException>();

    [Test]
    public async Task SetBillGoalAsync_SomeoneElsesGoal_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", OtherUsername));

        // Act & Assert
        await Assert.That(() => BuildSubject(Username).SetBillGoalAsync(Scenario.BillMappings["insurance"],
                new SaveYearlyCostGoal { SavingsGoalId = Scenario.SavingsGoalMappings["theirs"] }, CancellationToken))
            .Throws<NotFoundException>();
    }

    private YearlyCostsService BuildSubject(string username)
    {
        FixedTimeProvider clock = new(Now);

        SavingsGoalsService goals = new(CurrentUserFor(username), DbContextFactory,
            NullLogger<SavingsGoalsService>.Instance, clock);

        return new YearlyCostsService(CurrentUserFor(username), DbContextFactory,
            NullLogger<YearlyCostsService>.Instance, clock, new AccountScope(CurrentUserFor(username)), goals);
    }
}
