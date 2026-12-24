using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using BudgetMove = FinanceTracker.Contracts.Budgets.BudgetMove;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainBudgetMove = FinanceTracker.Domain.Budgeting.BudgetMove;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Budgets;

/// <summary>
/// Money moved between a user's budgets, Fun and Food at £100 a month each, both running since February. Nothing is
/// spent, so each carries £100 from February into March.
/// </summary>
public class BudgetMovesServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    /// <summary>
    /// Midday mid-March, far enough from a month's edge that the machine's time zone doesn't matter.
    /// </summary>
    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly BudgetMonth February = new(2026, 2);
    private static readonly BudgetMonth March = new(2026, 3);
    private static readonly BudgetMonth April = new(2026, 4);

    [Test]
    public async Task MoveMoneyAsync_TakesFromOneAndGivesTheOther()
    {
        // Arrange
        await SeedAsync();
        BudgetsService subject = BuildSubject(Username);

        // Act
        BudgetMove move = await subject.MoveMoneyAsync(Move("fun", "food", 30m, "Food shop ran over"),
            CancellationToken);

        BudgetMonthOverview overview = await subject.GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        BudgetStatus fun = overview.Budgets.Single(static x => x.Name == "Fun");
        BudgetStatus food = overview.Budgets.Single(static x => x.Name == "Food");

        using (Assert.Multiple())
        {
            await Assert.That((move.FromBudgetName, move.ToBudgetName, move.Amount, move.Month))
                .IsEqualTo(("Fun", "Food", 30m, March.FirstDay));

            await Assert.That((move.MovedBy, move.CanUndo)).IsEqualTo(((string?)null, true));
            await Assert.That((fun.Limit, fun.Moved, fun.Available)).IsEqualTo((100m, -30m, 170m));
            await Assert.That((food.Limit, food.Moved, food.Available)).IsEqualTo((100m, 30m, 230m));
            await Assert.That(overview.Moves.Single().Note).IsEqualTo("Food shop ran over");
        }
    }

    [Test]
    public async Task MoveMoneyAsync_AnotherUsersBudget_IsNotFound()
    {
        // Arrange
        await SeedAsync();

        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BudgetScenario.WithBudget("theirs", OtherUsername));

        // Act & Assert
        await Assert.That(async () =>
                await BuildSubject(Username).MoveMoneyAsync(Move("theirs", "food", 30m), CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task MoveMoneyAsync_ABudgetNotStartedYet_IsRefused()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.BudgetScenario.WithBudget("holiday", Username, userId => Budget(userId, "Holiday", April)));

        // Act & Assert
        await Assert.That(async () =>
                await BuildSubject(Username).MoveMoneyAsync(Move("holiday", "food", 30m), CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task UndoMoveAsync_GivesBothBackWhatTheyHad()
    {
        // Arrange
        await SeedAsync();
        BudgetsService subject = BuildSubject(Username);
        BudgetMove move = await subject.MoveMoneyAsync(Move("fun", "food", 30m), CancellationToken);

        // Act
        await subject.UndoMoveAsync(move.Id, CancellationToken);

        // Assert
        BudgetMonthOverview overview = await subject.GetMonthAsync(2026, 3, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(overview.Moves).IsEmpty();
            await Assert.That(overview.Budgets.Select(static x => x.Available)).IsEquivalentTo([200m, 200m]);
        }
    }

    [Test]
    public async Task UndoMoveAsync_LastMonths_IsNotFound()
    {
        // Arrange, a move in February, which rolls into March and stays as it was
        await SeedAsync();
        Guid moveId = await AddMoveAsync(February, "fun", "food", 30m);

        // Act & Assert
        await Assert.That(async () => await BuildSubject(Username).UndoMoveAsync(moveId, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task GetMonthAsync_LastMonth_ListsItsMovesWithoutUndo()
    {
        // Arrange
        await SeedAsync();
        await AddMoveAsync(February, "fun", "food", 30m);

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 2, CancellationToken);

        // Assert
        BudgetMove move = overview.Moves.Single();

        using (Assert.Multiple())
        {
            await Assert.That(move.CanUndo).IsFalse();
            await Assert.That(overview.Budgets.Single(static x => x.Name == "Food").Moved).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task GetMonthAsync_LastMonthsMove_RollsOverWithTheRest()
    {
        // Arrange
        await SeedAsync();
        await AddMoveAsync(February, "fun", "food", 30m);

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(overview.Moves).IsEmpty();
            await Assert.That(overview.Budgets.Single(static x => x.Name == "Fun").CarriedIn).IsEqualTo(70m);
            await Assert.That(overview.Budgets.Single(static x => x.Name == "Food").CarriedIn).IsEqualTo(130m);
        }
    }

    [Test]
    public async Task DeleteBudgetAsync_TakesItsMovesWithIt()
    {
        // Arrange
        await SeedAsync();
        BudgetsService subject = BuildSubject(Username);
        await subject.MoveMoneyAsync(Move("fun", "food", 30m), CancellationToken);

        // Act
        await subject.DeleteBudgetAsync(Scenario.BudgetMappings["fun"], CancellationToken);

        // Assert
        BudgetMonthOverview overview = await subject.GetMonthAsync(2026, 3, CancellationToken);
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(overview.Moves).IsEmpty();
            await Assert.That(overview.Budgets.Single().Available).IsEqualTo(200m);
            await Assert.That(await context.BudgetMoves.CountAsync(CancellationToken)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task GetMovesAsync_EveryMonthsNewestFirst()
    {
        // Arrange
        await SeedAsync();
        await AddMoveAsync(February, "fun", "food", 30m);
        BudgetsService subject = BuildSubject(Username);
        await subject.MoveMoneyAsync(Move("food", "fun", 10m), CancellationToken);

        // Act
        List<BudgetMove> moves = await subject.GetMovesAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(moves.Select(static x => x.Amount)).IsEquivalentTo([10m, 30m],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    private Task<TestingScenario> SeedAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BudgetScenario.WithBudget("fun", Username, userId => Budget(userId, "Fun", February)))
            .Do(s => s.BudgetScenario.WithBudget("food", Username, userId => Budget(userId, "Food", February)));

    private static DomainBudget Budget(Guid userId, string name, BudgetMonth from) =>
        new(userId, name, [Guid.CreateVersion7()], [], 100m, from, DomainRolloverMode.CarryUnderspend);

    private MoveBudgetMoney Move(string from, string to, decimal amount, string? note = null) => new()
    {
        FromBudgetId = Scenario.BudgetMappings[from],
        ToBudgetId = Scenario.BudgetMappings[to],
        Amount = amount,
        Note = note
    };

    /// <summary>
    /// Adds a move straight to the database, for a month the service no longer moves money in.
    /// </summary>
    private async Task<Guid> AddMoveAsync(BudgetMonth month, string from, string to, decimal amount)
    {
        DomainBudgetMove move = new(Scenario.UserMappings[Username], month, Scenario.BudgetMappings[from],
            Scenario.BudgetMappings[to], amount, null);

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        context.BudgetMoves.Add(move);
        await context.SaveChangesAsync(CancellationToken);

        return move.Id;
    }

    private BudgetsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<BudgetsService>.Instance,
            new FixedTimeProvider(Now), Substitute.For<ISavingsGoalsService>(), ResultCache);
}
