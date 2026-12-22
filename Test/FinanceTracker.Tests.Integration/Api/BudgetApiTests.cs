using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class BudgetApiTests : IntegrationTestBase
{
    [Test]
    public async Task AddBudget_CanBeReadShownForTheMonthUpdatedAndDeleted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IBudgetsService service = api.Get<IBudgetsService>();

        Classification shopping = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Shopping" }, CancellationToken);

        DateTime now = DateTime.Now;

        // Act
        Budget added = await service.AddBudgetAsync(Groceries(shopping, 400m), CancellationToken);
        Budget read = await service.GetBudgetAsync(added.Id, CancellationToken);
        BudgetMonthOverview month = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);
        Budget updated = await service.UpdateBudgetAsync(added.Id, Groceries(shopping, 450m), CancellationToken);
        await service.DeleteBudgetAsync(added.Id, CancellationToken);
        List<Budget> afterDelete = await service.GetBudgetsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Name).IsEqualTo("Groceries");
            await Assert.That(read.Limits.Single().Amount).IsEqualTo(400m);
            await Assert.That(month.Budgets.Single().Available).IsEqualTo(400m);
            await Assert.That(updated.MonthlyLimit).IsEqualTo(450m);
            await Assert.That(afterDelete).IsEmpty();
        }
    }

    [Test]
    public async Task AddOneOffBudget_HasItsOwnFigures_AndStaysOutOfTheMonth()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IBudgetsService service = api.Get<IBudgetsService>();

        Classification holiday = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Holiday" }, CancellationToken);

        DateTime now = DateTime.Now;
        DateOnly today = DateOnly.FromDateTime(now);
        SaveBudget trip = new()
        {
            Name = "Spain",
            TagIds = [holiday.ClassificationId],
            OneOff = new OneOffBudget { StartsOn = today.AddDays(-1), EndsOn = today.AddDays(5), Total = 1500m }
        };

        // Act
        Budget added = await service.AddBudgetAsync(trip, CancellationToken);
        List<Budget> oneOffs = await service.GetOneOffBudgetsAsync(CancellationToken).ToListAsync(CancellationToken);
        List<OneOffBudgetStatus> statuses = await service.GetOneOffStatusesAsync(CancellationToken);
        BudgetMonthOverview month = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(oneOffs.Single().Id).IsEqualTo(added.Id);
            await Assert.That(oneOffs.Single().OneOff!.EndsOn).IsEqualTo(today.AddDays(5));
            await Assert.That(statuses.Single().State).IsEqualTo(OneOffBudgetState.Running);
            await Assert.That(statuses.Single().Remaining).IsEqualTo(1500m);
            await Assert.That(month.Budgets).IsEmpty();
        }
    }

    [Test]
    public async Task OneOffBudget_SavedUpForInANewGoal_ThenTheGoalDeleted_KeepsTheBudget()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IBudgetsService service = api.Get<IBudgetsService>();
        ISavingsGoalsService goals = api.Get<ISavingsGoalsService>();

        Classification holiday = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Holiday" }, CancellationToken);

        DateOnly startsOn = DateOnly.FromDateTime(DateTime.Now).AddMonths(4);
        SaveBudget trip = new()
        {
            Name = "Trip away",
            TagIds = [holiday.ClassificationId],
            CreateSavingsGoal = true,
            OneOff = new OneOffBudget { StartsOn = startsOn, EndsOn = startsOn.AddDays(6), Total = 800m }
        };

        // Act
        Budget added = await service.AddBudgetAsync(trip, CancellationToken);
        SavingsGoal goal = await goals.GetSavingsGoalsAsync(CancellationToken).SingleAsync(CancellationToken);
        await Assert.ThrowsAsync<NameTakenException>(() => service.AddBudgetAsync(trip, CancellationToken));
        await goals.DeleteSavingsGoalAsync(goal.Id, CancellationToken);
        OneOffBudgetStatus kept = (await service.GetOneOffStatusesAsync(CancellationToken)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.SavingsGoalId).IsEqualTo(goal.Id);
            await Assert.That(goal.Target).IsEqualTo(800m);
            await Assert.That(kept.BudgetId).IsEqualTo(added.Id);
            await Assert.That(kept.SavingsGoalId).IsNull();
        }
    }

    [Test]
    public async Task AddBudget_Invalid_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IBudgetsService service = ApiFor(user).Get<IBudgetsService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.AddBudgetAsync(new SaveBudget { Name = "Empty" }, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task MoveMoney_ShowsInBothBudgetsAndTheMonth_ThenUndone()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IBudgetsService service = api.Get<IBudgetsService>();

        Classification shopping = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Shopping" }, CancellationToken);

        Budget groceries = await service.AddBudgetAsync(Groceries(shopping, 400m), CancellationToken);
        SaveBudget fun = Groceries(shopping, 100m);
        fun.Name = "Fun";
        Budget funBudget = await service.AddBudgetAsync(fun, CancellationToken);
        DateTime now = DateTime.Now;

        // Act
        BudgetMove move = await service.MoveMoneyAsync(new MoveBudgetMoney
        {
            FromBudgetId = funBudget.Id, ToBudgetId = groceries.Id, Amount = 25m, Note = "Food shop ran over"
        }, CancellationToken);

        BudgetMonthOverview moved = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);
        List<BudgetMove> allMoves = await service.GetMovesAsync(CancellationToken).ToListAsync(CancellationToken);
        await service.UndoMoveAsync(move.Id, CancellationToken);
        BudgetMonthOverview undone = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(moved.Budgets.Single(static x => x.Name == "Groceries").Available).IsEqualTo(425m);
            await Assert.That(moved.Budgets.Single(static x => x.Name == "Fun").Available).IsEqualTo(75m);
            await Assert.That(moved.Moves.Single().Note).IsEqualTo("Food shop ran over");
            await Assert.That(allMoves.Single().Id).IsEqualTo(move.Id);
            await Assert.That(undone.Moves).IsEmpty();
            await Assert.That(undone.Budgets.Single(static x => x.Name == "Groceries").Available).IsEqualTo(400m);
        }
    }

    [Test]
    public async Task MoveMoney_ToTheSameBudget_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IBudgetsService service = ApiFor(user).Get<IBudgetsService>();
        Guid budgetId = Guid.CreateVersion7();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.MoveMoneyAsync(new MoveBudgetMoney { FromBudgetId = budgetId, ToBudgetId = budgetId, Amount = 5m },
                CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task GetBudget_OfAnotherUser_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        ApiSession ownerApi = ApiFor(owner);

        Classification shopping = await ownerApi.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Shopping" }, CancellationToken);

        Budget budget = await ownerApi.Get<IBudgetsService>().AddBudgetAsync(Groceries(shopping, 400m),
            CancellationToken);

        IBudgetsService service = ApiFor(other).Get<IBudgetsService>();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetBudgetAsync(budget.Id, CancellationToken));
    }

    [Test]
    public async Task SplitTransaction_CountsOnlyItsPartsWithTheBudgetsTags()
    {
        // Arrange, a £100 shop of which £60 is groceries
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IClassificationService classifications = api.Get<IClassificationService>();

        Classification groceries = await classifications
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Groceries" }, CancellationToken);

        Classification household = await classifications
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Household" }, CancellationToken);

        IBudgetsService service = api.Get<IBudgetsService>();
        await service.AddBudgetAsync(Groceries(groceries, 400m), CancellationToken);
        DateTime now = DateTime.Now;

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", new TransactionDetailsFaker().Generate() with
            {
                Amount = -100m, Category = "PURCHASE", OccurredAt = DateTime.UtcNow, IsPending = false
            }));

        await api.Get<ITransactionsService>().SplitAsync(Scenario.TransactionMappings["shop"], new SplitTransaction
        {
            Parts =
            [
                new SplitTransactionPart { Amount = -60m, TagId = groceries.ClassificationId },
                new SplitTransactionPart { Amount = -30m, TagId = household.ClassificationId },
                new SplitTransactionPart { Amount = -10m }
            ]
        }, CancellationToken);

        // Act
        BudgetMonthOverview month = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(month.Budgets.Single().Spent).IsEqualTo(60m);
            await Assert.That(month.Unbudgeted).IsEqualTo(40m);
        }
    }

    [Test]
    public async Task AccountBudget_CountsAllSpendingOnItsAccountOnly()
    {
        // Arrange, £30 spent on a joint account and £20 on the main one
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        IBudgetsService service = api.Get<IBudgetsService>();
        DateTime now = DateTime.Now;

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithAccount("joint", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("joint-shop", "joint", Purchase(-30m)))
            .Do(s => s.TransactionScenario.WithTransaction("main-shop", "main", Purchase(-20m)));

        Guid joint = Scenario.AccountMappings["joint"];

        // Act
        List<BudgetAccount> accounts = await service.GetAccountsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        Budget budget = await service.AddBudgetAsync(new SaveBudget
        {
            Name = "Joint account", AccountIds = [joint], MonthlyLimit = 1500m
        }, CancellationToken);

        BudgetMonthOverview month = await service.GetMonthAsync(now.Year, now.Month, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts.Select(static x => x.AccountId))
                .IsEquivalentTo([joint, Scenario.AccountMappings["main"]]);

            await Assert.That(budget.AccountNames.Keys).IsEquivalentTo([joint]);
            await Assert.That(month.Budgets.Single().Spent).IsEqualTo(30m);
            await Assert.That(month.Unbudgeted).IsEqualTo(20m);
        }
    }

    private static TransactionDetails Purchase(decimal amount) => new TransactionDetailsFaker().Generate() with
    {
        Amount = amount, Category = "PURCHASE", OccurredAt = DateTime.UtcNow, IsPending = false,
        LabelledAsTransfer = false
    };

    private static SaveBudget Groceries(Classification tag, decimal limit) => new()
    {
        Name = "Groceries",
        TagIds = [tag.ClassificationId],
        MonthlyLimit = limit,
        RolloverMode = RolloverMode.CarryUnderspend
    };
}
