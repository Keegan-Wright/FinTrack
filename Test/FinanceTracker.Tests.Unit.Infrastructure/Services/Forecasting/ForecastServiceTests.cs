using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Forecasting;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Bill = FinanceTracker.Domain.Bills.Bill;
using Budget = FinanceTracker.Contracts.Budgets.Budget;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Forecasting;

public class ForecastServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DateOnly NextPayday = new(2026, 12, 31);

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly IPaydayAllocationService _paydayAllocationService = Substitute.For<IPaydayAllocationService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly List<SavingsGoal> _goals = [];
    private readonly List<Debt> _debts = [];

    public ForecastServiceTests()
    {
        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => _goals.ToAsyncEnumerable());

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => _debts.ToAsyncEnumerable());
        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns([]);
        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Budget>());
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation());
    }

    [Test]
    public async Task GetForecastAsync_PayFound_ForecastsEachPaydayFromTheBalanceAfterPending()
    {
        // Arrange, 1,000 in the account with 40 pending out, paid 2,400 on the last working day
        await SeedAsync()
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", Spent(-40m, pending: true)))
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "main", new DateOnly(2026, 10, 30),
                new DateOnly(2026, 11, 30)));

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert, three months on, pay on 31 December
        ForecastDay payday = forecast.Days.Single(x => x.Date == NextPayday);

        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days[0].Date).IsEqualTo(Today);
            await Assert.That(forecast.Days[^1].Date).IsEqualTo(Today.AddMonths(3));
            await Assert.That(forecast.Days[0].Balance).IsEqualTo(960m);
            await Assert.That(forecast.NextPayday).IsEqualTo(NextPayday);
            await Assert.That(forecast.SpendUntil).IsEqualTo(NextPayday.AddDays(-1));
            await Assert.That(payday.Items.Single().Kind).IsEqualTo(ForecastItemKind.Pay);
            await Assert.That(payday.Items.Single().Amount).IsEqualTo(2_400m);
            await Assert.That(payday.Balance).IsEqualTo(3_360m);

            await Assert.That(forecast.Days.Count(x => x.Items.Any(static i => i.Kind == ForecastItemKind.Pay)))
                .IsEqualTo(3);
        }
    }

    [Test]
    public async Task GetForecastAsync_BillUpcoming_TakesItOnItsDueDay()
    {
        // Arrange, 50 due on the 10th each month
        await SeedAsync()
            .Do(s => s.BillScenario.WithBill("phone", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Phone", "PHONE CO", BillFrequency.Monthly, 50m,
                    new DateOnly(2026, 1, 10), BillSource.Manual)));

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        ForecastDay due = forecast.Days.Single(x => x.Date == new DateOnly(2026, 12, 10));

        using (Assert.Multiple())
        {
            await Assert.That(due.Items.Single().Name).IsEqualTo("Phone");
            await Assert.That(due.Items.Single().Amount).IsEqualTo(-50m);
            await Assert.That(due.Balance).IsEqualTo(950m);
        }
    }

    [Test]
    public async Task GetForecastAsync_BillLastPaidByMovingMoneyToTheirCard_MovesItToTheCard()
    {
        // Arrange, the card paid off on the 15th from the current account, November's matched as a move to the card
        await SeedAsync()
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "card-1", "CREDIT_CARD", "Card", "GBP", BankAccountKind.Card)))
            .Do(s => s.BankAccountScenario.WithBalance("card", new AccountBalance(2_700m, -300m, Now, 3_000m)))
            .Do(s => s.BillScenario.WithBill("card payment", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Card payment", "CARD CO", BillFrequency.Monthly, 300m,
                    new DateOnly(2026, 1, 15), BillSource.Manual)))
            .Do(s => s.TransactionScenario.WithTransaction("november", "main",
                Spent(-300m, pending: false, new DateTime(2026, 11, 15, 9, 0, 0, DateTimeKind.Utc))))
            .Do(s => s.TransactionScenario.WithBillPayment("november", "card payment"));

        await MovedToAsync("november", "card");

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert, the card cleared and the total unchanged
        Guid cardId = Scenario.AccountMappings["card"];
        ForecastDay due = forecast.Days.Single(x => x.Date == new DateOnly(2026, 12, 15));

        using (Assert.Multiple())
        {
            await Assert.That(due.Items.Single().MovedToAccountId).IsEqualTo(cardId);
            await Assert.That(due.Accounts.Single(x => x.AccountId == cardId).Balance).IsEqualTo(0m);
            await Assert.That(due.Balance).IsEqualTo(forecast.Days[0].Balance);
        }
    }

    [Test]
    public async Task GetForecastAsync_StandingOrders_CountsThoseNotYetABillOnceAndBillsOnce()
    {
        // Arrange, a gym standing order not made into a bill yet, and rent's already a bill
        await SeedAsync()
            .Do(s => s.BankAccountScenario.WithStandingOrders("main",
                StandingOrder("GYM", 25m, new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc)),
                StandingOrder("LANDLORD", 700m, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc))));

        await BillFromStandingOrderAsync("LANDLORD");

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        List<ForecastDayItem> january = forecast.Days.Where(static x => x.Date.Month == 1)
            .SelectMany(static x => x.Items)
            .ToList();

        await Assert.That(january.Select(static x => (x.Name, x.Kind))).IsEquivalentTo(
            [("GYM", ForecastItemKind.StandingOrder), ("LANDLORD", ForecastItemKind.Bill)]);
    }

    [Test]
    public async Task GetForecastAsync_OneOffBudgets_SpreadsWhatsLeftOverTheirDaysAhead()
    {
        // Arrange, one running with 5 days left, one to come, then those with nothing to add
        await SeedAsync();
        DateOnly later = new(2027, 1, 10);

        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns(
        [
            OneOff("Running", OneOffBudgetState.Running, Today.AddDays(-5), Today.AddDays(4), remaining: 100m),
            OneOff("To come", OneOffBudgetState.Upcoming, later, later.AddDays(9), remaining: 500m),
            OneOff("Over", OneOffBudgetState.Running, Today.AddDays(-5), Today.AddDays(4), remaining: -20m),
            OneOff("Ended", OneOffBudgetState.Ended, Today.AddDays(-9), Today.AddDays(-2), remaining: 60m),
            OneOff("Next year", OneOffBudgetState.Upcoming, Today.AddMonths(8), Today.AddMonths(9), remaining: 900m)
        ]);

        _budgetsService.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Budget>());

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        List<(string Name, decimal Amount)> spent = forecast.Days.SelectMany(static x => x.Items)
            .Where(static x => x.Kind == ForecastItemKind.Budget)
            .Select(static x => (x.Name, x.Amount))
            .ToList();

        using (Assert.Multiple())
        {
            await Assert.That(spent.Count(static x => x == ("Running", -20m))).IsEqualTo(5);
            await Assert.That(spent.Count(static x => x == ("To come", -50m))).IsEqualTo(10);
            await Assert.That(spent).Count().IsEqualTo(15);
            await Assert.That(forecast.Days[^1].Balance).IsEqualTo(400m);
        }
    }

    [Test]
    public async Task GetForecastAsync_BudgetLeft_SpreadsItOverTheMonthsDaysLeft()
    {
        // Arrange, 270 of food left for the month to 30 December, paid on the last working day
        await SeedAsync()
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "main", new DateOnly(2026, 10, 30),
                new DateOnly(2026, 11, 30)));

        Guid foodId = Guid.NewGuid();

        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { new Budget { Id = foodId, Name = "Food" } }.ToAsyncEnumerable());

        _budgetsService.GetMonthAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview { Start = new DateOnly(2027, 6, 1), End = new DateOnly(2027, 6, 30) });

        _budgetsService.GetMonthAsync(2026, 12, Arg.Any<CancellationToken>()).Returns(new BudgetMonthOverview
        {
            Start = new DateOnly(2026, 11, 30),
            End = NextPayday.AddDays(-1),
            Budgets =
                [new BudgetStatus { BudgetId = foodId, Name = "Food", Limit = 400m, Spent = 130m, Remaining = 270m }]
        });

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert, 10 a day for the 27 days from today
        List<ForecastDayItem> food = forecast.Days.SelectMany(static x => x.Items)
            .Where(static x => x.Kind == ForecastItemKind.Budget)
            .ToList();

        using (Assert.Multiple())
        {
            await Assert.That(food.Count).IsEqualTo(27);
            await Assert.That(food.All(static x => x.Amount == -10m)).IsTrue();
            await Assert.That(food.All(x => x.AccountId == Scenario.AccountMappings["main"])).IsTrue();
            await Assert.That(forecast.Days.Single(x => x.Date == NextPayday.AddDays(-1)).Balance).IsEqualTo(730m);
        }
    }

    [Test]
    public async Task GetForecastAsync_SavingsAccount_IsInTheLowestPointButNotSafeToSpend()
    {
        // Arrange, no pay, so to the end of December's 28 days
        await SeedAsync().Do(s => s.BankAccountScenario.WithAccount("saver", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "saver-1", "SAVINGS", "Saver", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("saver", new AccountBalance(5_000m, 5_000m, Now)));

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.NextPayday).IsNull();
            await Assert.That(forecast.SpendUntil).IsEqualTo(new DateOnly(2026, 12, 31));
            await Assert.That(forecast.LowestBalance).IsEqualTo(6_000m);
            await Assert.That(forecast.LowestSpendableBalance).IsEqualTo(1_000m);
            await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(35.71m);
            await Assert.That(forecast.Accounts.Single(static x => x.Name == "Saver").IsSavings).IsTrue();
        }
    }

    [Test]
    public async Task GetForecastAsync_AccountInAnotherCurrency_IsntFollowed()
    {
        // Arrange, no pay, so to the end of December's 28 days
        using CultureScope culture = new("en-GB");

        await SeedAsync().Do(s => s.BankAccountScenario.WithAccount("euros", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "euros-1", "TRANSACTION", "Euros", "EUR")))
            .Do(s => s.BankAccountScenario.WithBalance("euros", new AccountBalance(3_000m, 3_000m, Now)));

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Accounts.Select(static x => x.Name)).IsEquivalentTo(["Main"]);
            await Assert.That(forecast.LowestBalance).IsEqualTo(1_000m);
            await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(35.71m);
        }
    }

    [Test]
    public async Task GetForecastAsync_PaydayAllocationMovesMoneyToSavings_MovesItTodayAndEachPayday()
    {
        // Arrange, 200 a payday moved to the saver, not moved yet this payday
        await SeedAsync()
            .Do(s => s.BankAccountScenario.WithAccount("saver", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "saver-1", "SAVINGS", "Saver", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("saver", new AccountBalance(0m, 0m, Now)))
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "main", new DateOnly(2026, 10, 30),
                new DateOnly(2026, 11, 30)));

        Guid mainId = Scenario.AccountMappings["main"];
        Guid saverId = Scenario.AccountMappings["saver"];
        Guid lineId = Guid.NewGuid();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation
        {
            IsSetUp = true,
            AccountId = mainId,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Id = lineId, Kind = AllocationLineKind.Elsewhere, Name = "Rainy day",
                    Destination = AllocationDestination.Account, DestinationAccountId = saverId
                }
            ],
            Payday = new AllocatedPayday
            {
                Lines =
                [
                    new AllocatedPaydayLine
                    {
                        LineId = lineId, Kind = AllocationLineKind.Elsewhere, Name = "Rainy day",
                        Destination = AllocationDestination.Account, Given = 200m,
                        Progress = AllocationLineProgress.Waiting
                    }
                ]
            }
        });

        // Act
        CashFlowForecast forecast = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        ForecastDay payday = forecast.Days.Single(x => x.Date == NextPayday);

        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days[0].Accounts.Single(x => x.AccountId == saverId).Balance).IsEqualTo(200m);
            await Assert.That(forecast.Days[0].Accounts.Single(x => x.AccountId == mainId).Balance).IsEqualTo(800m);
            await Assert.That(payday.Accounts.Single(x => x.AccountId == saverId).Balance).IsEqualTo(400m);

            await Assert.That(payday.Items.Select(static x => x.Kind))
                .IsEquivalentTo([ForecastItemKind.Pay, ForecastItemKind.PaydaySplit]);
        }
    }

    [Test]
    public async Task ChangeKeepAtLeastAsync_SavesItAndTakesItOffSafeToSpend()
    {
        // Arrange, no pay, so 1,000 over December's last 28 days, less 160 kept back
        await SeedAsync();

        // Act
        CashFlowForecast changed = await BuildSubject()
            .ChangeKeepAtLeastAsync(new ChangeKeepAtLeast { Amount = 160m }, CancellationToken);

        CashFlowForecast again = await BuildSubject().GetForecastAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.KeepAtLeast).IsEqualTo(160m);
            await Assert.That(changed.SafeToSpendPerDay).IsEqualTo(30m);
            await Assert.That(again.KeepAtLeast).IsEqualTo(160m);
            await Assert.That(again.SafeToSpendPerDay).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task ChangeKeepAtLeastAsync_ChangedTwice_KeepsOneSetting()
    {
        // Arrange
        await SeedAsync();
        ForecastService subject = BuildSubject();

        // Act
        await subject.ChangeKeepAtLeastAsync(new ChangeKeepAtLeast { Amount = 100m }, CancellationToken);

        CashFlowForecast forecast =
            await subject.ChangeKeepAtLeastAsync(new ChangeKeepAtLeast { Amount = 0m }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(forecast.KeepAtLeast).IsEqualTo(0m);
            await Assert.That(await context.ForecastSettings.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task WhatIfAsync_BillCancelledAndASpendOnce_ComparesWithTheForecastAsItIs()
    {
        // Arrange, 50 due on the 10th each month, no pay so safe to spend runs to 31 December
        await SeedAsync()
            .Do(s => s.BillScenario.WithBill("phone", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Phone", "PHONE CO", BillFrequency.Monthly, 50m,
                    new DateOnly(2026, 1, 10), BillSource.Manual)));

        TryWhatIf whatIf = new()
        {
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.CancelBill, TargetId = Scenario.BillMappings["phone"], Name = "Phone"
                },
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.OneOffSpend, Amount = 200m, On = new DateOnly(2026, 12, 20),
                    Name = "Sofa"
                }
            ]
        };

        // Act
        WhatIfResult result = await BuildSubject().WhatIfAsync(whatIf, CancellationToken);

        // Assert
        ForecastDay billDay = result.Forecast.Days.Single(x => x.Date == new DateOnly(2026, 12, 10));
        ForecastDay sofaDay = result.Forecast.Days.Single(x => x.Date == new DateOnly(2026, 12, 20));

        using (Assert.Multiple())
        {
            await Assert.That(result.Before.LowestBeforePayday).IsEqualTo(950m);
            await Assert.That(result.After.LowestBeforePayday).IsEqualTo(800m);
            await Assert.That(result.After.LowestBeforePaydayOn).IsEqualTo(new DateOnly(2026, 12, 20));
            await Assert.That(billDay.Items).IsEmpty();
            await Assert.That(sofaDay.Items.Single().Kind).IsEqualTo(ForecastItemKind.WhatIf);
            await Assert.That(result.Gone).IsEquivalentTo([false, false]);
        }
    }

    [Test]
    public async Task WhatIfAsync_MoreOffADebt_PaysItOffSoonerAndLowersTheSurplus()
    {
        // Arrange, 1,200 owed without interest at 100 a month, 100 more tried
        await SeedAsync();
        Guid debtId = Guid.NewGuid();

        _debts.Add(new Debt
        {
            Id = debtId, Name = "Car loan", Owed = 1_200m, MonthlyPayment = 100m,
            Forecast = new FinanceTracker.Contracts.Debts.DebtForecast { PaidOffOn = Today.AddMonths(12) }
        });

        TryWhatIf whatIf = new()
        {
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.MoreToDebt, TargetId = debtId, Amount = 100m, Name = "Car loan"
                }
            ]
        };

        // Act
        WhatIfResult result = await BuildSubject().WhatIfAsync(whatIf, CancellationToken);

        // Assert, without pay it goes on the first of each month
        WhatIfDebt debt = result.Debts.Single();

        using (Assert.Multiple())
        {
            await Assert.That(debt.PaidOffOn).IsEqualTo(Today.AddMonths(12));
            await Assert.That(debt.PaidOffOnAfter).IsEqualTo(Today.AddMonths(6));

            await Assert.That(result.Forecast.Days.Count(x => x.Items.Any(static i =>
                i.Kind == ForecastItemKind.WhatIf))).IsEqualTo(3);

            await Assert.That(result.After.SurplusPerMonth).IsLessThan(result.Before.SurplusPerMonth);
        }
    }

    [Test]
    public async Task WhatIfAsync_MoreToAGoal_ReachesItSooner()
    {
        // Arrange, 400 of 1,000 saved at 100 a month, 200 more tried
        await SeedAsync();
        Guid goalId = Guid.NewGuid();

        _goals.Add(new SavingsGoal
        {
            Id = goalId, Name = "Holiday", Target = 1_000m, Saved = 400m, MonthlyContribution = 100m
        });

        TryWhatIf whatIf = new()
        {
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.MoreToGoal, TargetId = goalId, Amount = 200m, Name = "Holiday"
                }
            ]
        };

        // Act
        WhatIfResult result = await BuildSubject().WhatIfAsync(whatIf, CancellationToken);

        // Assert
        WhatIfGoal goal = result.Goals.Single();

        using (Assert.Multiple())
        {
            await Assert.That(goal.ReachedBy).IsEqualTo(new DateOnly(2027, 6, 1));
            await Assert.That(goal.ReachedByAfter).IsEqualTo(new DateOnly(2027, 2, 1));
            await Assert.That(goal.Reached).IsFalse();
        }
    }

    [Test]
    public async Task WhatIfAsync_TakeALoan_BringsItInAndListsItAsADebt()
    {
        // Arrange, 1,000 now, 3,000 borrowed on the 10th at 300 a month for 12 months
        await SeedAsync();
        TryWhatIf whatIf = new()
        {
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.TakeLoan, Amount = 3_000m, On = new DateOnly(2026, 12, 10),
                    Name = "Car loan", Repayment = 300m, Months = 12, ArrivesInAccount = true
                }
            ]
        };

        // Act
        WhatIfResult result = await BuildSubject().WhatIfAsync(whatIf, CancellationToken);

        // Assert, repaid on 10 January and February, the forecast ending on 4 March
        WhatIfDebt loan = result.Debts.Single();

        using (Assert.Multiple())
        {
            await Assert.That(result.Forecast.Days[^1].Balance).IsEqualTo(1_000m + 3_000m - 600m);
            await Assert.That(loan.Name).IsEqualTo("Car loan");
            await Assert.That(loan.IsNew).IsTrue();
            await Assert.That(loan.PaidOffOnAfter).IsEqualTo(new DateOnly(2027, 12, 10));
            await Assert.That(loan.InterestAfter).IsEqualTo(600m);
        }
    }

    [Test]
    public async Task WhatIfAsync_GoalGone_ChangesNothingAndSaysSo()
    {
        // Arrange
        await SeedAsync();
        TryWhatIf whatIf = new()
        {
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.MoreToGoal, TargetId = Guid.NewGuid(), Amount = 50m, Name = "Gone"
                }
            ]
        };

        // Act
        WhatIfResult result = await BuildSubject().WhatIfAsync(whatIf, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Gone).IsEquivalentTo([true]);
            await Assert.That(result.After.SafeToSpendPerDay).IsEqualTo(result.Before.SafeToSpendPerDay);
            await Assert.That(result.After.SurplusPerMonth).IsEqualTo(result.Before.SurplusPerMonth);
        }
    }

    private static OneOffBudgetStatus OneOff(string name, OneOffBudgetState state, DateOnly startsOn,
        DateOnly endsOn, decimal remaining) => new()
    {
        BudgetId = Guid.NewGuid(), Name = name, State = state, StartsOn = startsOn, EndsOn = endsOn,
        Total = 1_000m, Remaining = remaining
    };

    private Task<TestingScenario> SeedAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "main-1", "TRANSACTION", "Main", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(1_000m, 1_000m, Now)));

    private static TransactionDetails Spent(decimal amount, bool pending, DateTime? occurredAt = null) =>
        new(Guid.NewGuid().ToString(), "SHOP", TransactionType.Debit, "PURCHASE", amount, "GBP",
            occurredAt ?? Now.AddHours(-1), pending, [], TransactionMetadata.None, false);

    private static StandingOrderDetails StandingOrder(string payee, decimal amount, DateTime nextPayment) =>
        new(payee, payee, "MONTHLY", "Active", "GBP", nextPayment, amount, nextPayment.AddYears(-1), amount,
            DateTime.MinValue, 0m, Now);

    /// <summary>
    /// Makes the account's standing order to <paramref name="payee"/> a bill, as a sync does.
    /// </summary>
    private async Task BillFromStandingOrderAsync(string payee)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid accountId = Scenario.AccountMappings["main"];

        BankAccount account = await context.BankAccounts.Include(static x => x.StandingOrders)
            .SingleAsync(x => x.Id == accountId, CancellationToken);

        context.Bills.Add(BillSeeder.FromStandingOrder(account, account.StandingOrders.Single(x => x.Payee == payee))!);
        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Marks a transaction as matched to money moved into another of the user's accounts.
    /// </summary>
    private async Task MovedToAsync(string transaction, string account)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings[transaction];

        BankTransaction moved = await context.BankTransactions.SingleAsync(x => x.Id == transactionId,
            CancellationToken);

        moved.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Scenario.AccountMappings[account],
            Now));

        await context.SaveChangesAsync(CancellationToken);
    }

    private ForecastService BuildSubject()
    {
        AccountScope accountScope = new(CurrentUserFor(Username));

        AccountService accountService = new(CurrentUserFor(Username), DbContextFactory,
            NullLogger<AccountService>.Instance, accountScope);

        return new ForecastService(CurrentUserFor(Username), DbContextFactory, NullLogger<ForecastService>.Instance,
            new FixedTimeProvider(Now), accountScope, accountService, _budgetsService, _paydayAllocationService,
            _savingsGoalsService, _debtsService);
    }
}
