using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Budgets;

/// <summary>
/// One-off budgets in <see cref="BudgetsService"/>, with their own figures and left out of everything monthly.
/// </summary>
public class OneOffBudgetsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";

    /// <summary>
    /// Midday mid-March, part way through the trip.
    /// </summary>
    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateOnly TripStartsOn = new(2026, 3, 10);
    private static readonly DateOnly TripEndsOn = new(2026, 3, 20);
    private static readonly DateOnly SummerStartsOn = new(2026, 6, 20);

    [Test]
    public async Task GetMonthAsync_LeavesOneOffBudgetsOut_AndCountsWhatTheyCoverAsBudgeted()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)))
            .Do(s => s.TransactionScenario.WithTransaction("dinner", "main", Spend(-40m, new DateTime(2026, 3, 12))))
            .Do(s => s.TransactionScenario.WithCustomClassification("dinner", "eating-out"));

        // Act
        BudgetMonthOverview overview = await BuildSubject().GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(overview.Budgets).IsEmpty();
            await Assert.That(overview.Unbudgeted).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task GetMonthAsync_ATripKeepingItsSpendingOut_LeavesItOutOfMonthlyBudgets()
    {
        // Arrange, £40 eating out on the trip and £25 at home after it
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("eating-out", Username, EatingOut))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: true)))
            .Do(s => s.TransactionScenario.WithTransaction("away", "main", Spend(-40m, new DateTime(2026, 3, 12))))
            .Do(s => s.TransactionScenario.WithCustomClassification("away", "eating-out"))
            .Do(s => s.TransactionScenario.WithTransaction("home", "main", Spend(-25m, new DateTime(2026, 3, 22))))
            .Do(s => s.TransactionScenario.WithCustomClassification("home", "eating-out"));

        // Act
        BudgetMonthOverview overview = await BuildSubject().GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        BudgetStatus eatingOut = overview.Budgets.Single();
        await Assert.That(eatingOut.Spent).IsEqualTo(25m);
    }

    [Test]
    public async Task GetBudgetsAsync_LeavesOneOffBudgetsOut()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("eating-out", Username, EatingOut))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)));

        // Act
        List<Budget> budgets = await BuildSubject().GetBudgetsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(budgets.Select(static x => x.Name)).IsEquivalentTo(["Eating out"]);
    }

    [Test]
    public async Task GetBudgetAsync_AOneOff_HasNoMonthlyLimit()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)));

        // Act
        Budget trip = await BuildSubject().GetBudgetAsync(Scenario.BudgetMappings["trip"], CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(trip.MonthlyLimit).IsEqualTo(0m);
            await Assert.That(trip.Limits).IsEmpty();
        }
    }

    [Test]
    public async Task MoveMoneyAsync_ToAOneOff_IsRefused()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("eating-out", Username, EatingOut))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)));

        MoveBudgetMoney move = new()
        {
            FromBudgetId = Scenario.BudgetMappings["eating-out"],
            ToBudgetId = Scenario.BudgetMappings["trip"],
            Amount = 50m
        };

        // Act & Assert
        await Assert.That(async () => await BuildSubject().MoveMoneyAsync(move, CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task DeletingItsSavingsGoal_KeepsTheTrip_WithoutTheGoal()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("fund", Username))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)));

        await using (FinanceTrackerContext writer = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            DomainBudget trip = await writer.Budgets.SingleAsync(CancellationToken);
            SavingsGoal goal = await writer.SavingsGoals.SingleAsync(CancellationToken);
            trip.LinkSavingsGoal(goal, TripStartsOn);
            await writer.SaveChangesAsync(CancellationToken);

            writer.SavingsGoals.Remove(goal);
            await writer.SaveChangesAsync(CancellationToken);
        }

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DomainBudget kept = await context.Budgets.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(kept.SavingsGoalId).IsNull();
            await Assert.That(kept.OneOff!.Total).IsEqualTo(1500m);
        }
    }

    [Test]
    public async Task GetOneOffBudgetsAsync_GivesOnlyOneOffs_WithTheirDays()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("eating-out", Username, EatingOut))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: true)));

        // Act
        List<Budget> budgets =
            await BuildSubject().GetOneOffBudgetsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        Budget trip = budgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That(trip.OneOff!.StartsOn).IsEqualTo(TripStartsOn);
            await Assert.That(trip.OneOff.EndsOn).IsEqualTo(TripEndsOn);
            await Assert.That(trip.OneOff.CountsFrom).IsNull();
            await Assert.That(trip.OneOff.Total).IsEqualTo(1500m);
            await Assert.That(trip.OneOff.KeepsOutOfMonthly).IsTrue();
        }
    }

    [Test]
    public async Task GetOneOffStatusesAsync_CountsFromBeforeItStarts_AndNothingOutsideItsDays()
    {
        // Arrange, flights in January, a meal before it counts, one on its first day
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("trip", Username,
                userId => OneOff(userId, "Spain", TripStartsOn, TripEndsOn, new DateOnly(2026, 1, 10))))
            .Do(s => SpendOn(s, "early", -15m, new DateTime(2026, 1, 9)))
            .Do(s => SpendOn(s, "flights", -400m, new DateTime(2026, 1, 10)))
            .Do(s => SpendOn(s, "dinner", -40m, new DateTime(2026, 3, 10)));

        // Act
        OneOffBudgetStatus trip = (await BuildSubject().GetOneOffStatusesAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(trip.State).IsEqualTo(OneOffBudgetState.Running);
            await Assert.That(trip.Spent).IsEqualTo(440m);
            await Assert.That(trip.PaidBefore).IsEqualTo(400m);
            await Assert.That(trip.Remaining).IsEqualTo(1060m);
        }
    }

    [Test]
    public async Task GetOneOffStatusesAsync_OverlappingAndApart_EachCountsItsOwnDaysOnce()
    {
        // Arrange, one over all of February, one within it, one a year before
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("kitchen", Username, userId =>
                OneOff(userId, "Kitchen", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28))))
            .Do(s => s.BudgetScenario.WithBudget("weekend", Username, userId =>
                OneOff(userId, "Weekend", new DateOnly(2026, 2, 6), new DateOnly(2026, 2, 8))))
            .Do(s => s.BudgetScenario.WithBudget("last-year", Username, userId =>
                OneOff(userId, "Last year", new DateOnly(2025, 2, 1), new DateOnly(2025, 2, 10))))
            .Do(s => SpendOn(s, "in-both", -10m, new DateTime(2026, 2, 7)))
            .Do(s => SpendOn(s, "in-kitchen", -20m, new DateTime(2026, 2, 28)))
            .Do(s => SpendOn(s, "in-last-year", -40m, new DateTime(2025, 2, 10)));

        // Act
        List<OneOffBudgetStatus> statuses = await BuildSubject().GetOneOffStatusesAsync(CancellationToken);

        // Assert
        await Assert.That(statuses.ToDictionary(static x => x.Name, static x => x.Spent)).IsEquivalentTo(
            new Dictionary<string, decimal> { ["Kitchen"] = 30m, ["Weekend"] = 10m, ["Last year"] = 40m });
    }

    [Test]
    public async Task GetOneOffStatusesAsync_RunningThenUpcomingThenEnded_ItsLastDayStillRunning()
    {
        // Arrange, today is 15 March
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("ended", Username, userId =>
                OneOff(userId, "Ended", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 14))))
            .Do(s => s.BudgetScenario.WithBudget("upcoming", Username, userId =>
                OneOff(userId, "Upcoming", new DateOnly(2026, 3, 16), new DateOnly(2026, 3, 20))))
            .Do(s => s.BudgetScenario.WithBudget("last-day", Username, userId =>
                OneOff(userId, "Last day", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 15))));

        // Act
        List<OneOffBudgetStatus> statuses = await BuildSubject().GetOneOffStatusesAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(statuses.Select(static x => x.Name).SequenceEqual(["Last day", "Upcoming", "Ended"]))
                .IsTrue();

            await Assert.That(statuses.Select(static x => x.State).SequenceEqual(
                [OneOffBudgetState.Running, OneOffBudgetState.Upcoming, OneOffBudgetState.Ended])).IsTrue();
        }
    }

    [Test]
    public async Task AddThenUpdateBudgetAsync_AOneOff_SavesItsDaysAndTotal()
    {
        // Arrange
        await SeedAsync();
        BudgetsService subject = BuildSubject();
        Budget added = await subject.AddBudgetAsync(SaveTrip(1500m), CancellationToken);
        SaveBudget changes = SaveTrip(1650m);
        changes.OneOff!.EndsOn = TripEndsOn.AddDays(2);
        changes.OneOff.CountsFrom = TripStartsOn.AddDays(-30);

        // Act
        await subject.UpdateBudgetAsync(added.Id, changes, CancellationToken);
        Budget saved = await subject.GetBudgetAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.OneOff!.Total).IsEqualTo(1500m);
            await Assert.That(saved.OneOff!.Total).IsEqualTo(1650m);
            await Assert.That(saved.OneOff.EndsOn).IsEqualTo(TripEndsOn.AddDays(2));
            await Assert.That(saved.OneOff.CountsFrom).IsEqualTo(TripStartsOn.AddDays(-30));
        }
    }

    [Test]
    public async Task UpdateBudgetAsync_OnceItsEnded_ChangesOnlyItsNameAndTotal()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.ClassificationScenario.WithClassification("travel", Username, "Travel"))
            .Do(s => s.BudgetScenario.WithBudget("ended", Username, userId =>
                OneOff(userId, "Ended", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 14))));

        SaveBudget changes = SaveTrip(900m);
        changes.Name = "Wales";
        changes.TagIds = [Scenario.ClassificationMappings["travel"]];

        // Act
        Budget saved = await BuildSubject().UpdateBudgetAsync(Scenario.BudgetMappings["ended"], changes,
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(saved.Name).IsEqualTo("Wales");
            await Assert.That(saved.OneOff!.Total).IsEqualTo(900m);
            await Assert.That(saved.OneOff.StartsOn).IsEqualTo(new DateOnly(2026, 3, 1));
            await Assert.That(saved.OneOff.EndsOn).IsEqualTo(new DateOnly(2026, 3, 14));
            await Assert.That(saved.TagIds).IsEquivalentTo([Scenario.ClassificationMappings["eating-out"]]);
        }
    }

    [Test]
    public async Task UpdateBudgetAsync_IntoTheOtherKind_IsRefused()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("eating-out", Username, EatingOut))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId => Trip(userId, keepsOutOfMonthly: false)));

        SaveBudget monthly = SaveTrip(0m);
        monthly.OneOff = null;

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(async () => await BuildSubject().UpdateBudgetAsync(
                Scenario.BudgetMappings["trip"], monthly, CancellationToken)).Throws<InvalidOperationException>();

            await Assert.That(async () => await BuildSubject().UpdateBudgetAsync(
                    Scenario.BudgetMappings["eating-out"], SaveTrip(10m), CancellationToken))
                .Throws<InvalidOperationException>();
        }
    }

    [Test]
    public async Task AddBudgetAsync_MakingAGoal_AimsItAndSaysWhatToSaveAMonth()
    {
        // Arrange, three whole months ahead
        await SeedAsync();
        BudgetsService subject = BuildSubject();
        SaveBudget summer = SaveSummer();
        summer.CreateSavingsGoal = true;

        // Act
        Budget added = await subject.AddBudgetAsync(summer, CancellationToken);
        OneOffBudgetStatus status = (await subject.GetOneOffStatusesAsync(CancellationToken)).Single();

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SavingsGoal goal = await context.SavingsGoals.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(added.SavingsGoalId).IsEqualTo(goal.Id);
            await Assert.That(goal.Name).IsEqualTo("Summer away");
            await Assert.That(goal.Target).IsEqualTo(1500m);
            await Assert.That(goal.TargetDate).IsEqualTo(SummerStartsOn.ToDateTime(TimeOnly.MinValue));
            await Assert.That(goal.MonthlyContribution).IsEqualTo(500m);
            await Assert.That(status.SavingsGoalName).IsEqualTo("Summer away");
            await Assert.That(status.SetAsidePerMonth).IsEqualTo(500m);
        }
    }

    [Test]
    public async Task AddBudgetAsync_MakingAGoalWithATakenName_IsRefusedAndAddsNothing()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("taken", Username, static userId =>
                new SavingsGoal(userId, "Summer away", 0m, 0m, 0m, null)));

        SaveBudget summer = SaveSummer();
        summer.CreateSavingsGoal = true;

        // Act & Assert
        await Assert.That(async () => await BuildSubject().AddBudgetAsync(summer, CancellationToken))
            .Throws<NameTakenException>();

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.Budgets.AnyAsync(CancellationToken)).IsFalse();
    }

    [Test]
    public async Task GetOneOffStatusesAsync_PartSavedAndPartPaidAhead_AsksOnlyForTheRest()
    {
        // Arrange, 1,500 less the 300 paid ahead and the 600 saved, over three months
        await SeedAsync()
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("fund", Username, static userId =>
                new SavingsGoal(userId, "Holiday fund", 600m, 0m, 0m, null)));

        await SpendOn(Scenario, "flights", -300m, new DateTime(2026, 3, 1));
        SaveBudget summer = SaveSummer();
        summer.SavingsGoalId = Scenario.SavingsGoalMappings["fund"];
        summer.OneOff!.CountsFrom = new DateOnly(2026, 2, 1);
        BudgetsService subject = BuildSubject();

        // Act
        await subject.AddBudgetAsync(summer, CancellationToken);
        OneOffBudgetStatus status = (await subject.GetOneOffStatusesAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(status.Saved).IsEqualTo(600m);
            await Assert.That(status.SetAsidePerMonth).IsEqualTo(200m);
        }
    }

    [Test]
    public async Task UpdateBudgetAsync_WithoutItsGoal_StopsSavingInItAndKeepsTheGoal()
    {
        // Arrange
        await SeedAsync().Do(s => s.SavingsGoalScenario.WithSavingsGoal("fund", Username));
        BudgetsService subject = BuildSubject();
        SaveBudget summer = SaveSummer();
        summer.SavingsGoalId = Scenario.SavingsGoalMappings["fund"];
        Budget added = await subject.AddBudgetAsync(summer, CancellationToken);

        // Act
        Budget saved = await subject.UpdateBudgetAsync(added.Id, SaveSummer(), CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(added.SavingsGoalId).IsNotNull();
            await Assert.That(saved.SavingsGoalId).IsNull();
            await Assert.That(await context.SavingsGoals.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddBudgetAsync_GoalAlreadySavingForAnotherStillToStart_IsRefused()
    {
        // Arrange
        await SeedAsync().Do(s => s.SavingsGoalScenario.WithSavingsGoal("fund", Username));
        BudgetsService subject = BuildSubject();
        SaveBudget summer = SaveSummer();
        summer.SavingsGoalId = Scenario.SavingsGoalMappings["fund"];
        await subject.AddBudgetAsync(summer, CancellationToken);

        // Act & Assert
        await Assert.That(async () => await subject.AddBudgetAsync(summer, CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task AddBudgetAsync_SomeoneElsesGoal_IsNotFound()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.UserScenario.WithUser("secondary"))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", "secondary"));

        SaveBudget summer = SaveSummer();
        summer.SavingsGoalId = Scenario.SavingsGoalMappings["theirs"];

        // Act & Assert
        await Assert.That(async () => await BuildSubject().AddBudgetAsync(summer, CancellationToken))
            .Throws<NotFoundException>();
    }

    private Task<TestingScenario> SeedAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.ClassificationScenario.WithClassification("eating-out", Username, "Eating out"));

    private DomainBudget EatingOut(Guid userId) =>
        new(userId, "Eating out", [Scenario.ClassificationMappings["eating-out"]], [], 200m, new BudgetMonth(2026, 3),
            DomainRolloverMode.None);

    private DomainBudget Trip(Guid userId, bool keepsOutOfMonthly) =>
        new(userId, "Spain", [Scenario.ClassificationMappings["eating-out"]], [],
            new OneOffBudgetDetails(TripStartsOn, TripEndsOn, TripStartsOn, 1500m, keepsOutOfMonthly));

    private DomainBudget OneOff(Guid userId, string name, DateOnly startsOn, DateOnly endsOn,
        DateOnly? countsFrom = null) =>
        new(userId, name, [Scenario.ClassificationMappings["eating-out"]], [],
            new OneOffBudgetDetails(startsOn, endsOn, countsFrom ?? startsOn, 1500m, false));

    private SaveBudget SaveTrip(decimal total) => new()
    {
        Name = "Spain",
        TagIds = [Scenario.ClassificationMappings["eating-out"]],
        OneOff = new OneOffBudget { StartsOn = TripStartsOn, EndsOn = TripEndsOn, Total = total }
    };

    /// <summary>
    /// Still to start, three whole months after <see cref="Now"/>.
    /// </summary>
    private SaveBudget SaveSummer() => new()
    {
        Name = "Summer away",
        TagIds = [Scenario.ClassificationMappings["eating-out"]],
        OneOff = new OneOffBudget { StartsOn = SummerStartsOn, EndsOn = SummerStartsOn.AddDays(13), Total = 1500m }
    };

    /// <summary>
    /// Adds spending tagged as eating out.
    /// </summary>
    private static async Task<TestingScenario> SpendOn(TestingScenario scenario, string name, decimal amount,
        DateTime on)
    {
        await scenario.TransactionScenario.WithTransaction(name, "main", Spend(amount, on));
        await scenario.TransactionScenario.WithCustomClassification(name, "eating-out");

        return scenario;
    }

    private static TransactionDetails Spend(decimal amount, DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Type = TransactionType.Debit,
            Category = "PURCHASE",
            OccurredAt = DateTime.SpecifyKind(occurredAt.AddHours(12), DateTimeKind.Utc),
            IsPending = false,
            LabelledAsTransfer = false
        };

    private BudgetsService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<BudgetsService>.Instance,
            new FixedTimeProvider(Now),
            new SavingsGoalsService(CurrentUserFor(Username), DbContextFactory,
                NullLogger<SavingsGoalsService>.Instance, new FixedTimeProvider(Now)), ResultCache);
}
