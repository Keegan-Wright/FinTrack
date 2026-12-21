using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Health;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Health;

/// <summary>
/// The health figures, with today in July 2025, so June is the month just ended.
/// </summary>
public class HealthServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Today = new(2025, 7, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly INetWorthService _netWorth = Substitute.For<INetWorthService>();
    private readonly IHouseholdMemberService _householdMembers = Substitute.For<IHouseholdMemberService>();

    public HealthServiceTests()
    {
        _netWorth.GetBalanceHistoriesAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountBalanceHistory>());

        _householdMembers.GetHouseholdIncomeAsync(Arg.Any<CancellationToken>()).Returns(new HouseholdIncome());
    }

    [Test]
    public async Task GetHealthAsync_NoTransactions_HasNoMonths()
    {
        // Arrange
        await SeedAccountsAsync();

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        await Assert.That(figures.Months).IsEmpty();
    }

    [Test]
    public async Task GetHealthAsync_MovedIntoSavings_IsTheSavingsRate()
    {
        // Arrange, 300 in and 100 back out of the saver, each pair's saver half counted
        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(2000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("out", "current", Money(-300m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("in", "saver", Money(300m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("back", "saver", Money(-100m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("back-in", "current", Money(100m, 6)));

        await PairAsync("out", "in");
        await PairAsync("back", "back-in");

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        HealthMonth june = figures.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That((june.Year, june.MonthNumber)).IsEqualTo((2025, 6));
            await Assert.That(june.MoneyIn).IsEqualTo(2000m);
            await Assert.That(june.Saved).IsEqualTo(200m);
            await Assert.That(june.SavingsRate).IsEqualTo(10);
        }
    }

    [Test]
    public async Task GetHealthAsync_HouseholdEarnsMoreThanCameIn_RatesAreOfTheHouseholdIncome()
    {
        // Arrange, 2000 in, but Sam's pay goes into an account the user doesn't see
        _householdMembers.GetHouseholdIncomeAsync(Arg.Any<CancellationToken>())
            .Returns(new HouseholdIncome { Monthly = 4000m, IsKnown = true });

        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(2000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("out", "current", Money(-400m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("in", "saver", Money(400m, 6)));

        await PairAsync("out", "in");

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        HealthMonth june = figures.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(figures.HouseholdIncome).IsEqualTo(4000m);
            await Assert.That(june.MoneyIn).IsEqualTo(2000m);
            await Assert.That(june.Income).IsEqualTo(4000m);
            await Assert.That(june.SavingsRate).IsEqualTo(10);
            await Assert.That(figures.RunwayWithIncome).IsNull();
        }
    }

    [Test]
    public async Task GetHealthAsync_MoreCameInThanTheHouseholdEarns_RatesAreOfMoneyIn()
    {
        // Arrange, the pay already in the user's accounts isn't counted twice
        _householdMembers.GetHouseholdIncomeAsync(Arg.Any<CancellationToken>())
            .Returns(new HouseholdIncome { Monthly = 1500m, IsKnown = true });

        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(2000m, 6)));

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        await Assert.That(figures.Months.Single().Income).IsEqualTo(2000m);
    }

    [Test]
    public async Task GetHealthAsync_TransfersMarkedWithoutTheirOtherHalf_CountOnceBySavingsSide()
    {
        // Arrange, 300 in marked by the user with nothing paired, 100 out with each half linked only to the account
        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(2000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("out", "current", Money(-300m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("in", "saver", Money(300m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("back", "saver", Money(-100m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("back-in", "current", Money(100m, 6)));

        await LinkAsync("out", static (x, at) => x.MarkAsTransfer(at));
        await LinkAsync("in", static (x, at) => x.MarkAsTransfer(at));
        Guid current = Scenario.AccountMappings["current"];
        Guid saver = Scenario.AccountMappings["saver"];

        await LinkAsync("back", (x, at) =>
            x.DecideTransfer(TransferInfo.Matched(TransferReason.OwnAccountReference, null, current, at)));

        await LinkAsync("back-in", (x, at) =>
            x.DecideTransfer(TransferInfo.Matched(TransferReason.OwnAccountReference, null, saver, at)));

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        HealthMonth june = figures.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That(june.Saved).IsEqualTo(200m);
            await Assert.That(june.SavingsRate).IsEqualTo(10);
        }
    }

    [Test]
    public async Task GetHealthAsync_TagGoal_CountsUnlessMovedToASavingsAccount()
    {
        // Arrange, the pot payment counts, the tagged move into the saver is counted there already
        TestingScenario scenario = await SeedAccountsAsync()
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "Holiday"))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(1000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("pot", "current", Money(-50m, 6)))
            .Do(s => s.TransactionScenario.WithCustomClassification("pot", "holiday"))
            .Do(s => s.TransactionScenario.WithTransaction("out", "current", Money(-100m, 6)))
            .Do(s => s.TransactionScenario.WithCustomClassification("out", "holiday"))
            .Do(s => s.TransactionScenario.WithTransaction("in", "saver", Money(100m, 6)));

        await PairAsync("out", "in");
        await AddTagGoalAsync(scenario.ClassificationMappings["holiday"]);

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        await Assert.That(figures.Months.Single().Saved).IsEqualTo(150m);
    }

    [Test]
    public async Task GetHealthAsync_Bills_AreFixed_AndDebtsAgainstIncome()
    {
        // Arrange
        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(2000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "current", Money(-600m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "current", Money(-400m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("loan", "current", Money(-200m, 6)));

        await LinkAsync("rent", static (transaction, now) => transaction.DecideBillPayment(
            BillPayment.Matched(Guid.NewGuid(), now)));

        await LinkDebtAsync("loan");

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert, the loan payment is spending too, so flexible
        HealthMonth june = figures.Months.Single();

        using (Assert.Multiple())
        {
            await Assert.That((june.Fixed, june.Flexible)).IsEqualTo((600m, 600m));
            await Assert.That(june.FixedShare).IsEqualTo(50);
            await Assert.That(june.DebtPaid).IsEqualTo(200m);
            await Assert.That(june.DebtToIncome).IsEqualTo(10);
        }
    }

    [Test]
    public async Task GetHealthAsync_Runway_IsEasyAccessOverAverageSpending_CardsLeftOut()
    {
        // Arrange, 900 spent in May and 1200 in June, 3000 to hand at June's end
        TestingScenario scenario = await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("may", "current", Money(-900m, 5)))
            .Do(s => s.TransactionScenario.WithTransaction("june", "current", Money(-1200m, 6)));

        Balances(scenario, ("current", 1000m), ("saver", 2000m), ("card", -500m));

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        HealthMonth june = figures.Months[^1];

        using (Assert.Multiple())
        {
            await Assert.That(figures.RunwayByNeeds).IsFalse();
            await Assert.That(june.EasyAccess).IsEqualTo(3000m);
            await Assert.That(june.SpendingAverage).IsEqualTo(1050m);
            await Assert.That(june.Runway).IsEqualTo(2.9m);
        }
    }

    [Test]
    public async Task GetHealthAsync_GroupedTags_RunwayGoesByNeeds()
    {
        // Arrange
        await SeedAccountsAsync()
            .Do(s => s.ClassificationScenario.WithClassification("need", Username, "Rent", TagGroup.Need))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "current", Money(-500m, 6)))
            .Do(s => s.TransactionScenario.WithCustomClassification("rent", "need"))
            .Do(s => s.TransactionScenario.WithTransaction("fun", "current", Money(-300m, 6)));

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(figures.RunwayByNeeds).IsTrue();
            await Assert.That(figures.Months.Single().SpendingAverage).IsEqualTo(500m);
        }
    }

    [Test]
    public async Task GetHealthAsync_PastTheLines_PointsThemOut()
    {
        // Arrange, nothing to hand, nothing saved, 30% to debts and bills 70% of income
        await SeedAccountsAsync()
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Money(1000m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "current", Money(-700m, 6)))
            .Do(s => s.TransactionScenario.WithTransaction("loan", "current", Money(-300m, 6)));

        await LinkAsync("rent", static (transaction, now) => transaction.DecideBillPayment(
            BillPayment.Matched(Guid.NewGuid(), now)));

        await LinkDebtAsync("loan");

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        await Assert.That(figures.Pointers).IsEquivalentTo(
        [
            "Runway under 3 months", "Saving under 10% of income", "Bills over 50% of income"
        ]);
    }

    [Test]
    public async Task GetHealthAsync_ACategoryAboveItsAverageThreeMonthsRunning_IsPointedOut()
    {
        // Arrange, 50 a month from December to March, then 100 a month
        TestingScenario scenario = await SeedAccountsAsync();
        DateOnly december = new(2024, 12, 1);

        for (int month = 0; month < 7; month++)
        {
            DateOnly when = december.AddMonths(month);
            decimal amount = month < 4 ? -50m : -100m;

            await scenario.TransactionScenario.WithTransaction($"meal-{month}", "current",
                Money(amount, when.Month, when.Year, "Eating out"));
        }

        // Act
        HealthFigures figures = await BuildSubject().GetHealthAsync(CancellationToken);

        // Assert
        await Assert.That(figures.Pointers).Contains("Eating out above its average 3 months running");
    }

    private Task<TestingScenario> SeedAccountsAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("saver", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "saver-1", "SAVINGS", "Saver", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "card-1", "CREDIT_CARD", "Card", "GBP")));

    private static TransactionDetails Money(decimal amount, int month, int year = 2025,
        params string[] classifications) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            OccurredAt = new DateTime(year, month, 10, 12, 0, 0, DateTimeKind.Utc),
            Category = "PURCHASE",
            ProviderClassifications = classifications
        };

    /// <summary>
    /// Makes two transactions the halves of a transfer between their accounts.
    /// </summary>
    private async Task PairAsync(string one, string other)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction first = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings[one], CancellationToken);

        BankTransaction second = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings[other], CancellationToken);

        first.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, second.Id, second.AccountId, Today));
        second.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, first.Id, first.AccountId, Today));
        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task LinkAsync(string name, Action<BankTransaction, DateTime> link)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction transaction = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings[name], CancellationToken);

        link(transaction, Today);
        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task LinkDebtAsync(string name)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction transaction = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings[name], CancellationToken);

        context.Entry(transaction).ComplexProperty(static x => x.DebtPayment).CurrentValue =
            new DebtPayment(Guid.NewGuid(), DecisionSource.User, Today);

        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task AddTagGoalAsync(Guid tagId)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SavingsGoal goal = new(Scenario.UserMappings[Username], "Holiday", 0m, 0m, 1000m, null);
        goal.TrackTags([tagId], 0m, new DateOnly(2025, 1, 1), SavingsDirection.MoneyOut);
        context.SavingsGoals.Add(goal);
        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Each account's closing balance on the last day of June.
    /// </summary>
    private void Balances(TestingScenario scenario, params (string Account, decimal Balance)[] balances) =>
        _netWorth.GetBalanceHistoriesAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(_ => balances.Select(x => new AccountBalanceHistory
            {
                AccountId = scenario.AccountMappings[x.Account],
                Points = [new BalancePoint { Date = new DateOnly(2025, 6, 30), Amount = x.Balance }]
            }).ToAsyncEnumerable());

    private HealthService BuildSubject()
    {
        FixedTimeProvider time = new(Today);
        ICurrentUser user = CurrentUserFor(Username);

        AccountService accounts = new(user, DbContextFactory, NullLogger<AccountService>.Instance,
            new AccountScope(user));

        return new HealthService(user, DbContextFactory, NullLogger<HealthService>.Instance, time,
            new AccountScope(user), accounts, _netWorth, _householdMembers);
    }
}
