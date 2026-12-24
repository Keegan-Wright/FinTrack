using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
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
    private readonly IYearlyCostsService _yearlyCostsService = Substitute.For<IYearlyCostsService>();

    public PaydayAllocationServiceTests()
    {
        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { new Budget { Id = FoodId, Name = "Food" } }.ToAsyncEnumerable());

        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), true, Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview
            {
                Budgets = [new BudgetStatus { BudgetId = FoodId, Name = "Food", Limit = 350m, CarriedIn = 50m }]
            });

        _budgetsService.GetOneOffStatusesAsync(true, Arg.Any<CancellationToken>()).Returns([]);

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());

        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), true, Arg.Any<CancellationToken>())
            .Returns(new DebtPayoffPlan
            {
                Settings = new DebtPayoffSettings(),
                Avalanche = new DebtPayoffOutcome(),
                Snowball = new DebtPayoffOutcome(),
                AsTheyAre = new DebtPayoffOutcome()
            });

        _billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());
    }

    [Test]
    public async Task GetAllocationAsync_NoneSetUpAndNoPay_SuggestsLinesForAnAccountToBeChosen()
    {
        // Arrange
        await SeedAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.IsSetUp).IsFalse();
            await Assert.That(allocation.AccountId).IsEqualTo(Guid.Empty);
            await Assert.That(allocation.Payday).IsNull();

            await Assert.That(allocation.Lines.Select(static x => (x.Kind, x.TargetId))).IsEquivalentTo(
                [(AllocationLineKind.Budget, (Guid?)FoodId), (AllocationLineKind.Remainder, null)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetAllocationAsync_NoneSetUpButPayFound_SuggestsOneForThePayWorkedOut()
    {
        // Arrange
        await SeedWithPayAsync();
        await SyncPayAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert, food 350 less the 50 carried in, the rest left
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(allocation.IsSetUp).IsFalse();
            await Assert.That(allocation.AccountId).IsEqualTo(Scenario.AccountMappings["main"]);
            await Assert.That(allocation.Basis).IsEqualTo(AllocationBasis.Pay);
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(2_400m);

            await Assert.That(allocation.Payday.Lines.Select(static x => x.Given))
                .IsEquivalentTo([300m, 2_100m], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(allocation.Payday.Lines.Select(static x => x.LineId))
                .IsEquivalentTo(allocation.Lines.Select(static x => x.Id));

            await Assert.That(await context.PaydayAllocations.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    [Test]
    [Arguments(OneOffBudgetState.Upcoming, true, 250)]
    [Arguments(OneOffBudgetState.Ended, true, 0)]
    [Arguments(OneOffBudgetState.Ended, false, 40)]
    public async Task GetAllocationAsync_GoalSavingForAOneOffBudget_AsksWhatItNeedsUntilItStarts(
        OneOffBudgetState state, bool stillAimedAtIt, decimal expected)
    {
        // Arrange, a goal putting in 40 a month of its own, 250 needed for the trip before it starts
        await SeedWithPayAsync();
        await SyncPayAsync();
        DateOnly startsOn = new(2026, 10, 1);
        Guid fundId = Guid.NewGuid();

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new SavingsGoal
            {
                Id = fundId, Name = "Trip fund", MonthlyContribution = 40m, Target = 1_000m,
                TargetDate = startsOn.AddYears(stillAimedAtIt ? 0 : 1).ToDateTime(TimeOnly.MinValue)
            }
        }.ToAsyncEnumerable());

        _budgetsService.GetOneOffStatusesAsync(true, Arg.Any<CancellationToken>()).Returns(
        [
            new OneOffBudgetStatus
            {
                Name = "Trip away", State = state, StartsOn = startsOn, EndsOn = startsOn.AddDays(6),
                SavingsGoalId = fundId, SetAsidePerMonth = state == OneOffBudgetState.Upcoming ? 250m : 0m
            }
        ]);

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        await Assert.That(allocation.Payday!.Lines.Single(static x => x.Kind == AllocationLineKind.SavingsGoal).Asked)
            .IsEqualTo(expected);
    }

    [Test]
    public async Task GetChoicesAsync_GivesTheirAccountsBudgetsGoalsAndDebts()
    {
        // Arrange
        await SeedAsync().Do(s => s.BankAccountScenario.WithAccount("saver", "bank"));
        Guid saverId = Scenario.AccountMappings["saver"];
        Guid holidayId = Guid.NewGuid();

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new SavingsGoal { Id = holidayId, Name = "Holiday", AccountId = saverId }
        }.ToAsyncEnumerable());

        // Act
        PaydayAllocationChoices choices = await BuildSubject().GetChoicesAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(choices.Accounts.Select(static x => x.Id))
                .IsEquivalentTo([Scenario.AccountMappings["main"], saverId]);

            await Assert.That(choices.Budgets.Select(static x => x.Name)).IsEquivalentTo(["Food"]);
            await Assert.That(choices.SavingsGoals.Single().AccountId).IsEqualTo(saverId);
            await Assert.That(choices.Debts).IsEmpty();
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
    public async Task SaveAllocationAsync_DebtInTheirPayoffPlan_AsksWhatThePlanPaysItThisMonth()
    {
        // Arrange, the loan's own 100 a month and the plan's 150 extra
        await SeedAsync();
        Debt loan = Loan("Car loan");
        Debt card = Loan("Card");
        Debts(loan, card);

        _debtsService.GetPayoffPlanAsync(Arg.Is<DebtPayoffSettings?>(x => x == null), true,
                Arg.Any<CancellationToken>())
            .Returns(new DebtPayoffPlan
            {
                Settings = new DebtPayoffSettings { Strategy = PayoffStrategy.Snowball, Extra = 150m },
                Avalanche = new DebtPayoffOutcome(),
                Snowball = new DebtPayoffOutcome
                {
                    Debts =
                    [
                        new DebtPayoffItem
                        {
                            DebtId = loan.Id, Name = loan.Name, ThisMonth = 250m, Forecast = new DebtForecast()
                        }
                    ]
                },
                AsTheyAre = new DebtPayoffOutcome()
            });

        // Act
        YourPaydayAllocation allocation = await BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1_000m,
            Lines = [DebtLine(loan.Id), DebtLine(card.Id), Line(AllocationLineKind.Remainder)]
        }, CancellationToken);

        // Assert, the card isn't in the plan so asks its own payment
        AllocatedPayday payday = allocation.Payday!;

        using (Assert.Multiple())
        {
            await Assert.That(payday.Lines[0].Asked).IsEqualTo(250m);
            await Assert.That(payday.Lines[1].Asked).IsEqualTo(100m);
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
    public async Task SaveAllocationAsync_BudgetsGoneSinceSaved_StillSavesSoALineCanBeRemoved()
    {
        // Arrange, two budget lines saved, then both budgets gone
        await SeedAsync();
        Guid birthdaysId = Guid.NewGuid();

        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new Budget { Id = FoodId, Name = "Food" }, new Budget { Id = birthdaysId, Name = "Birthdays" }
        }.ToAsyncEnumerable());

        PaydayAllocationService subject = BuildSubject();

        YourPaydayAllocation first = await subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.Pay,
            Lines = [BudgetLine(FoodId), BudgetLine(birthdaysId)]
        }, CancellationToken);

        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Budget>());

        // Act, the birthdays line removed, the food line kept though its budget is gone too
        YourPaydayAllocation second = await subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.Pay,
            Lines = [BudgetLine(FoodId, first.Lines[0].Id)]
        }, CancellationToken);

        // Assert
        await Assert.That(second.Lines.Select(static x => x.TargetId)).IsEquivalentTo([(Guid?)FoodId]);
    }

    [Test]
    public async Task SaveAllocationAsync_NewLineForABudgetTheyDontSee_IsStillNotFound()
    {
        // Arrange
        await SeedAsync();
        PaydayAllocationService subject = BuildSubject();

        await subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.Pay, Lines = [BudgetLine(FoodId)]
        }, CancellationToken);

        // Act, Assert
        await Assert.That(() => subject.SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.Pay,
            Lines = [BudgetLine(FoodId), BudgetLine(Guid.NewGuid())]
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
    public async Task GetAllocationAsync_MovedIn_SharesOutTransfersFromThatAccountThisPeriod()
    {
        // Arrange, a calendar month as no pay's been found, with a refund that isn't moved in
        await SeedMovedInAsync()
            .Do(s => s.TransactionScenario.WithTransaction("this-month", "main", Pay("FROM JOINT", 1_800m, 11, 2)))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main", Pay("SHOP REFUND", 50m, 11, 3)));

        await MovedInFromJointAsync("this-month");
        await SaveMovedInAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.FromAccountId).IsEqualTo(Scenario.AccountMappings["joint"]);
            await Assert.That(allocation.FromAccountName).IsNotEmpty();
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(1_800m);
            await Assert.That(allocation.Payday.IsExpected).IsFalse();
        }
    }

    [Test]
    public async Task GetAllocationAsync_MovedInNotYetThisPeriod_ExpectsLastPeriods()
    {
        // Arrange
        await SeedMovedInAsync()
            .Do(s => s.TransactionScenario.WithTransaction("last-month", "main", Pay("FROM JOINT", 1_700m, 10, 3)));

        await MovedInFromJointAsync("last-month");
        await SaveMovedInAsync();

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Payday!.Amount).IsEqualTo(1_700m);
            await Assert.That(allocation.Payday.IsExpected).IsTrue();
        }
    }

    [Test]
    public async Task SaveAllocationAsync_MovedInFromSomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        await SeedAsync()
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank"));

        // Act, Assert
        await Assert.That(() => BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.MovedIn,
            FromAccountId = Scenario.AccountMappings["theirs"]
        }, CancellationToken)).Throws<NotFoundException>();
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

    private Task<TestingScenario> SeedMovedInAsync() =>
        SeedAsync().Do(s => s.BankAccountScenario.WithAccount("joint", "bank"));

    private Task<YourPaydayAllocation> SaveMovedInAsync() =>
        BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"], Basis = AllocationBasis.MovedIn,
            FromAccountId = Scenario.AccountMappings["joint"], Lines = [Line(AllocationLineKind.Remainder)]
        }, CancellationToken);

    /// <summary>
    /// Marks a transaction into the main account as matched to one out of the joint account.
    /// </summary>
    private async Task MovedInFromJointAsync(string transaction)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings[transaction];

        BankTransaction movedIn = await context.BankTransactions.SingleAsync(x => x.Id == transactionId,
            CancellationToken);

        movedIn.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, partnerTransactionId: null,
            Scenario.AccountMappings["joint"], Now));

        await context.SaveChangesAsync(CancellationToken);
    }

    private void BillsDue(Guid accountId, DateOnly due, decimal expected) =>
        _billsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), true, Arg.Any<CancellationToken>())
            .Returns(new BillMonthOverview
            {
                Bills =
                [
                    new BillStatus
                    {
                        Bill = new Bill { Name = "Rent", Payee = "LANDLORD", AccountId = accountId,
                            AccountName = "Main" },
                        Periods = [new BillPeriod { Due = due, Expected = expected }]
                    }
                ]
            });

    private static PaydayAllocationLine Line(AllocationLineKind kind) => new() { Kind = kind };

    private static PaydayAllocationLine DebtLine(Guid debtId) =>
        new() { Kind = AllocationLineKind.Debt, TargetId = debtId };

    private void Debts(params Debt[] debts) =>
        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => debts.ToAsyncEnumerable());

    private static Debt Loan(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        StartingBalance = 1_000m,
        StartedOn = new DateOnly(2026, 1, 1),
        MonthlyPayment = 100m,
        Owed = 900m,
        Forecast = new DebtForecast()
    };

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
            _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);
}
