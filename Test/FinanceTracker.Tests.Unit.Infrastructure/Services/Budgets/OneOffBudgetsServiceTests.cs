using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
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
/// One-off budgets in <see cref="BudgetsService"/>, which leaves them out of everything monthly.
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
            trip.LinkSavingsGoal(goal);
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
            new FixedTimeProvider(Now));
}
