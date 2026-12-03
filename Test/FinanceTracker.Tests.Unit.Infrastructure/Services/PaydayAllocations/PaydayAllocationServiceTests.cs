using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Infrastructure.Services.PayPeriods;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

public class PaydayAllocationServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid FoodId = Guid.NewGuid();

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly IBillsService _billsService = Substitute.For<IBillsService>();

    public PaydayAllocationServiceTests()
    {
        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { new Budget { Id = FoodId, Name = "Food" } }.ToAsyncEnumerable());
        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview
            {
                Budgets = [new BudgetStatus { BudgetId = FoodId, Name = "Food", Limit = 350m, CarriedIn = 50m }]
            });
        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());
        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
    }

    [Test]
    public async Task GetAllocationAsync_NoneSetUp_SaysSo()
    {
        // Arrange
        await SeedAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.IsSetUp).IsFalse();
            await Assert.That(allocation.Payday).IsNull();
        }
    }

    [Test]
    public async Task SaveAllocationAsync_FixedAmount_StoresItAndWorksOutThisPayday()
    {
        // Arrange
        await SeedAsync();
        Guid accountId = Scenario.AccountMappings["main"];
        BillsDue(accountId, new DateOnly(2026, 11, 20), 500m);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = accountId,
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 2_400m,
            Lines = [Line(AllocationLineKind.Bills), BudgetLine(FoodId), Line(AllocationLineKind.Remainder)]
        }, CancellationToken);

        // Assert, bills 500, food 350 less the 50 carried in, the rest left over
        AllocatedPayday payday = allocation.Payday!;
        using (Assert.Multiple())
        {
            await Assert.That(allocation.IsSetUp).IsTrue();
            await Assert.That(allocation.Lines.All(static x => x.Id != Guid.Empty)).IsTrue();
            await Assert.That(payday.Amount).IsEqualTo(2_400m);
            await Assert.That(payday.IsExpected).IsFalse();
            await Assert.That(payday.Lines.Select(static x => x.Given))
                .IsEquivalentTo([500m, 300m, 1_600m], TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(payday.Lines[1].Name).IsEqualTo("Food");
            await Assert.That(payday.Left).IsEqualTo(0m);
            await Assert.That(payday.PayDay).IsEqualTo(new DateOnly(2026, 11, 1));
            await Assert.That(payday.NextPayDay).IsEqualTo(new DateOnly(2026, 12, 1));
        }
    }

    [Test]
    public async Task SaveAllocationAsync_Again_ReplacesItKeepingLineIds()
    {
        // Arrange
        await SeedAsync();
        Guid accountId = Scenario.AccountMappings["main"];
        PaydayAllocationService subject = BuildSubject();
        YourPaydayAllocation first = await subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = accountId, Basis = AllocationBasis.FixedAmount, FixedAmount = 1_000m,
            Lines = [BudgetLine(FoodId)]
        }, CancellationToken);
        Guid foodLineId = first.Lines[0].Id;

        // Act
        YourPaydayAllocation second = await subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = accountId, Basis = AllocationBasis.FixedAmount, FixedAmount = 1_200m,
            Lines = [Line(AllocationLineKind.Remainder), BudgetLine(FoodId, foodLineId)]
        }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(await context.PaydayAllocations.CountAsync(CancellationToken)).IsEqualTo(1);
            await Assert.That(second.FixedAmount).IsEqualTo(1_200m);
            await Assert.That(second.Lines[1].Id).IsEqualTo(foodLineId);
            await Assert.That(second.Payday!.Lines[0].Given).IsEqualTo(900m);
        }
    }

    [Test]
    public async Task GetAllocationAsync_BudgetAskingForItsFullLimit_ReadsBackEncrypted()
    {
        // Arrange
        await SeedAsync();
        PaydayAllocationLine full = BudgetLine(FoodId);
        full.FullLimit = true;
        await BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.FixedAmount, FixedAmount = 1_000m,
            Lines = [full]
        }, CancellationToken);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert, the whole 350 rather than less the 50 carried in
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Lines[0].FullLimit).IsTrue();
            await Assert.That(allocation.Payday!.Lines[0].Asked).IsEqualTo(350m);
        }
    }

    [Test]
    public async Task SaveAllocationAsync_SomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank"));

        // Act, Assert
        await Assert.That(() => BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["theirs"], Basis = AllocationBasis.Pay
        }, CancellationToken)).Throws<NotFoundException>();
    }

    [Test]
    public async Task SaveAllocationAsync_BudgetTheyDontSee_IsNotFound()
    {
        // Arrange
        await SeedAsync();

        // Act, Assert
        await Assert.That(() => BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.Pay,
            Lines = [BudgetLine(Guid.NewGuid())]
        }, CancellationToken)).Throws<NotFoundException>();
    }

    [Test]
    public async Task GetAllocationAsync_PayThisPeriodSeen_SharesOutThePay()
    {
        // Arrange, paid 30 October, so the period runs from then
        await SeedWithPayAsync();
        await SyncPayAsync();
        await SaveAsync(AllocationBasis.Pay);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(2_400m);
            await Assert.That(allocation.Payday.IsExpected).IsFalse();
            await Assert.That(allocation.Payday.PayDay).IsEqualTo(new DateOnly(2026, 10, 30));
        }
    }

    [Test]
    public async Task GetAllocationAsync_PayNotFound_SharesOutNothingYet()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync(AllocationBasis.Pay);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(0m);
            await Assert.That(allocation.Payday.IsExpected).IsTrue();
        }
    }

    [Test]
    public async Task GetAllocationAsync_AllMoneyIn_SharesOutWhatCameInOnPayday()
    {
        // Arrange, 2,400 pay and 100 more on payday, 30 October
        await SeedWithPayAsync()
            .Do(s => s.TransactionScenario.WithTransaction("gift", "main", Pay("A FRIEND", 100m, 10, 30)));
        await SyncPayAsync();
        await SaveAsync(AllocationBasis.AllMoneyIn);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(2_500m);
            await Assert.That(allocation.Payday.IsExpected).IsFalse();
        }
    }

    [Test]
    public async Task DeleteAllocationAsync_RemovesIt_AndSaysWhenThereWasNone()
    {
        // Arrange
        await SeedAsync();
        await SaveAsync(AllocationBasis.Pay);
        PaydayAllocationService subject = BuildSubject();

        // Act
        bool deleted = await subject.DeleteAllocationAsync(CancellationToken);
        bool again = await subject.DeleteAllocationAsync(CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsTrue();
            await Assert.That(again).IsFalse();
            await Assert.That(await context.PaydayAllocations.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    private Task<YourPaydayAllocation> SaveAsync(AllocationBasis basis) =>
        BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = basis, Lines = [Line(AllocationLineKind.Remainder)]
        }, CancellationToken);

    private void BillsDue(Guid accountId, DateOnly due, decimal expected) =>
        _billsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BillMonthOverview
            {
                Bills =
                [
                    new BillStatus
                    {
                        Bill = new Bill { Name = "Rent", Payee = "LANDLORD", AccountId = accountId, AccountName = "Main" },
                        Periods = [new BillPeriod { Due = due, Expected = expected }]
                    }
                ]
            });

    private static PaydayAllocationLine Line(AllocationLineKind kind) => new() { Kind = kind };

    private static PaydayAllocationLine BudgetLine(Guid budgetId, Guid lineId = default) =>
        new() { Id = lineId, Kind = AllocationLineKind.Budget, TargetId = budgetId };

    private Task<TestingScenario> SeedAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

    private Task<TestingScenario> SeedWithPayAsync() =>
        SeedAsync()
            .Do(s => s.TransactionScenario.WithTransaction("august", "main", Pay("ACME LTD", 2400m, 8, 28)))
            .Do(s => s.TransactionScenario.WithTransaction("september", "main", Pay("ACME LTD", 2400m, 9, 30)))
            .Do(s => s.TransactionScenario.WithTransaction("october", "main", Pay("ACME LTD", 2400m, 10, 30)));

    private static Domain.OpenBanking.Transactions.TransactionDetails Pay(string description, decimal amount,
        int month, int day) =>
        PaySyncServiceTests.Paid(description, amount, month, day);

    private Task<bool> SyncPayAsync() =>
        new PaySyncService(CurrentUserFor(Username), DbContextFactory, NullLogger<PaySyncService>.Instance,
            new FixedTimeProvider(Now)).SyncAsync(CancellationToken);

    private PaydayAllocationService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), _budgetsService,
            _savingsGoalsService, _debtsService, _billsService);
}
