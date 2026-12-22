using FinanceTracker.Contracts;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;
using SavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.SavingsGoals;

public class SavingsGoalsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Test]
    public async Task AddSavingsGoalAsync_ValidRequest_PersistsForCurrentUserAndReturnsMapped()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        SavingsGoalsService subject = BuildSubject(Username);
        DateTime goalDate = DateTime.UtcNow.Date.AddMonths(3);

        // Act
        SavingsGoal added = await subject.AddSavingsGoalAsync(new SaveSavingsGoal
        {
            Name = "Emergency",
            Saved = 100,
            MonthlyContribution = 10,
            Target = 1000,
            TargetDate = goalDate
        }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DomainSavingsGoal persisted = await context.SavingsGoals.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(added.Name).IsEqualTo("Emergency");
            await Assert.That(added.Saved).IsEqualTo(100m);
            await Assert.That(added.MonthlyContribution).IsEqualTo(10m);
            await Assert.That(added.Target).IsEqualTo(1000m);
            await Assert.That(added.TargetDate).IsEqualTo(goalDate);
            await Assert.That(persisted.UserId).IsEqualTo(Scenario.UserMappings[Username]);
            await Assert.That(persisted.Name).IsEqualTo("Emergency");
        }
    }

    [Test]
    public async Task AddSavingsGoalAsync_InvalidName_ThrowsAndPersistsNothing()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        await Assert.ThrowsAsync<ArgumentException>(() => subject.AddSavingsGoalAsync(new SaveSavingsGoal
        {
            Name = " ",
            Saved = 0,
            MonthlyContribution = 0,
            Target = 0,
            TargetDate = null
        }, CancellationToken));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.SavingsGoals.CountAsync(CancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task AddSavingsGoalAsync_NameTheyAlreadyHave_ThrowsAndPersistsNothing()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("holiday", Username, userId =>
                new DomainSavingsGoal(userId, "Holiday", 0, 0, 1000, null)));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        NameTakenException? exception = await Assert.ThrowsAsync<NameTakenException>(() =>
            subject.AddSavingsGoalAsync(new SaveSavingsGoal { Name = "holiday", Target = 500 }, CancellationToken));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(exception!.Message).IsEqualTo("You already have a savings goal called holiday");
            await Assert.That(await context.SavingsGoals.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddSavingsGoalAsync_NameAnotherUserHas_IsAllowed()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", OtherUsername, userId =>
                new DomainSavingsGoal(userId, "Holiday", 0, 0, 1000, null)));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        SavingsGoal added = await subject.AddSavingsGoalAsync(new SaveSavingsGoal { Name = "Holiday", Target = 500 },
            CancellationToken);

        // Assert
        await Assert.That(added.Name).IsEqualTo("Holiday");
    }

    [Test]
    public async Task UpdateSavingsGoalAsync_ToAnotherGoalsName_ThrowsAndKeepsTheName()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("holiday", Username, userId =>
                new DomainSavingsGoal(userId, "Holiday", 0, 0, 1000, null)))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("car", Username, userId =>
                new DomainSavingsGoal(userId, "Car", 0, 0, 1000, null)));

        SavingsGoalsService subject = BuildSubject(Username);
        Guid carId = Scenario.SavingsGoalMappings["car"];

        // Act
        await Assert.ThrowsAsync<NameTakenException>(() => subject.UpdateSavingsGoalAsync(carId,
            new SaveSavingsGoal { Name = "Holiday", Target = 1000 }, CancellationToken));

        // Assert
        await Assert.That((await subject.GetSavingsGoalAsync(carId, CancellationToken)).Name).IsEqualTo("Car");
    }

    [Test]
    public async Task GetSavingsGoalsAsync_ReturnsOnlyCurrentUsersGoals()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("mine", Username, userId =>
                new DomainSavingsGoal(userId, "Mine", 1, 2, 3, null)))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", OtherUsername, userId =>
                new DomainSavingsGoal(userId, "Theirs", 1, 2, 3, null)));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        List<SavingsGoal> items = await subject.GetSavingsGoalsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(items.Select(x => x.Name)).IsEquivalentTo(["Mine"]);
    }

    [Test]
    public async Task GetSavingsGoalsAsync_MapsAllFields()
    {
        // Arrange
        DateTime goalDate = new(2027, 1, 31, 0, 0, 0, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("holiday", Username, userId =>
                new DomainSavingsGoal(userId, "Holiday", 250.50m, 75m, 2000m, goalDate)));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        SavingsGoal item = (await subject.GetSavingsGoalsAsync(CancellationToken).ToListAsync(CancellationToken))
            .Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(item.Name).IsEqualTo("Holiday");
            await Assert.That(item.Saved).IsEqualTo(250.50m);
            await Assert.That(item.MonthlyContribution).IsEqualTo(75m);
            await Assert.That(item.Target).IsEqualTo(2000m);
            await Assert.That(item.TargetDate).IsEqualTo(goalDate);
        }
    }

    [Test]
    public async Task GetSavingsGoalsAsync_WhenUserHasNoSavingsGoals_ReturnsEmpty()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        List<SavingsGoal> items = await subject.GetSavingsGoalsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(items.Count).IsEqualTo(0);
    }

    [Test]
    public async Task DeleteSavingsGoalAsync_WhenExists_RemovesGoalAndReturnsTrue()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("disposable", Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("kept", Username));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        bool deleted = await subject.DeleteSavingsGoalAsync(Scenario.SavingsGoalMappings["disposable"],
            CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<Guid> remaining = await context.SavingsGoals.Select(x => x.Id).ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsTrue();
            await Assert.That(remaining).IsEquivalentTo([Scenario.SavingsGoalMappings["kept"]]);
        }
    }

    [Test]
    public async Task DeleteSavingsGoalAsync_SavedInByABillAndAnEvent_UnlinksBothSoTheyStillLoad()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("insurance", Username))
            .Do(s => s.BillScenario.WithBill("insurance", Username, "main", static (userId, accountId) =>
                new Domain.Bills.Bill(userId, accountId, "Car insurance", "INSURER", Domain.Bills.BillFrequency.Yearly,
                    640m, new DateOnly(2026, 6, 1), Domain.Bills.BillSource.Manual)))
            .Do(s => s.CalendarEventScenario.WithEvent("licence", Username, static userId =>
                new Domain.Calendar.CalendarEvent(userId, "TV licence", new DateOnly(2026, 2, 1),
                    Domain.Calendar.EventRecurrence.Yearly)));

        Guid goalId = Scenario.SavingsGoalMappings["insurance"];

        await using (FinanceTrackerContext linking = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            DomainSavingsGoal goal = await linking.SavingsGoals.SingleAsync(CancellationToken);
            (await linking.Bills.SingleAsync(CancellationToken)).LinkSavingsGoal(goal, new DateOnly(2026, 3, 15));
            (await linking.CalendarEvents.SingleAsync(CancellationToken)).LinkSavingsGoal(goal);
            await linking.SaveChangesAsync(CancellationToken);
        }

        // Act
        await BuildSubject(Username).DeleteSavingsGoalAsync(goalId, CancellationToken);

        // Assert, loading checks their integrity tags
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((await context.Bills.SingleAsync(CancellationToken)).SavingsGoalId).IsNull();
            await Assert.That((await context.CalendarEvents.SingleAsync(CancellationToken)).SavingsGoalId).IsNull();
        }
    }

    [Test]
    public async Task DeleteSavingsGoalAsync_SavedInForAOneOffBudget_UnlinksItSoItStillLoads()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("holiday", Username, "Holiday"))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("fund", Username))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId =>
                new Domain.Budgeting.Budget(userId, "Trip away", [Scenario.ClassificationMappings["holiday"]], [],
                    new Domain.Budgeting.OneOffBudgetDetails(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 14),
                        new DateOnly(2026, 6, 1), 1500m, false))));

        await using (FinanceTrackerContext linking = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            DomainSavingsGoal goal = await linking.SavingsGoals.SingleAsync(CancellationToken);
            (await linking.Budgets.SingleAsync(CancellationToken)).LinkSavingsGoal(goal, new DateOnly(2026, 3, 15));
            await linking.SaveChangesAsync(CancellationToken);
        }

        // Act
        await BuildSubject(Username).DeleteSavingsGoalAsync(Scenario.SavingsGoalMappings["fund"], CancellationToken);

        // Assert, loading checks its integrity tag
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That((await context.Budgets.SingleAsync(CancellationToken)).SavingsGoalId).IsNull();
    }

    [Test]
    public async Task DeleteSavingsGoalAsync_WhenNotFound_ReturnsFalse()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        bool deleted = await subject.DeleteSavingsGoalAsync(Guid.NewGuid(), CancellationToken);

        // Assert
        await Assert.That(deleted).IsFalse();
    }

    [Test]
    public async Task DeleteSavingsGoalAsync_WhenOwnedByAnotherUser_ReturnsFalseAndKeepsGoal()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", OtherUsername));

        SavingsGoalsService subject = BuildSubject(Username);

        // Act
        bool deleted = await subject.DeleteSavingsGoalAsync(Scenario.SavingsGoalMappings["theirs"],
            CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsFalse();
            await Assert.That(await context.SavingsGoals.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddSavingsGoalAsync_BackedByAnAccount_SavedIsItsBalance()
    {
        // Arrange
        await SeedAccountsAsync(Username, balance: 1234.56m);

        // Act
        SavingsGoal added = await BuildSubject(Username).AddSavingsGoalAsync(Backed("savings"), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.Source).IsEqualTo(SavingsGoalSource.Account);
            await Assert.That(added.Saved).IsEqualTo(1234.56m);
            await Assert.That(added.AccountName).IsEqualTo("Rainy Day");
        }
    }

    [Test]
    public async Task AddSavingsGoalAsync_AccountAlreadyBacksAGoal_Throws()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        SavingsGoalsService subject = BuildSubject(Username);
        await subject.AddSavingsGoalAsync(Backed("savings"), CancellationToken);

        // Act & Assert
        await Assert.That(async () => await subject.AddSavingsGoalAsync(Backed("savings"), CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments("card")]
    [Arguments("theirs")]
    public async Task AddSavingsGoalAsync_CardOrAnotherUsersAccount_Throws(string accountName)
    {
        // Arrange
        await SeedAccountsAsync(Username);

        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("their-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "their-bank"));

        // Act & Assert
        await Assert.That(async () => await BuildSubject(Username)
                .AddSavingsGoalAsync(Backed(accountName), CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task GetSavingsGoalsAsync_TrackingTags_CountsWhatsTaggedSinceItsDay()
    {
        // Arrange
        await SeedAccountsAsync(Username)
            .Do(s => s.ClassificationScenario.WithClassification("car", Username, "Car fund"))
            .Do(s => s.TransactionScenario.WithTransaction("paid-in", "savings", Moved(300m, new DateTime(2026, 3, 2))))
            .Do(s => s.TransactionScenario.WithCustomClassification("paid-in", "car"))
            .Do(s => s.TransactionScenario.WithTransaction("before", "savings", Moved(999m, new DateTime(2026, 1, 2))))
            .Do(s => s.TransactionScenario.WithCustomClassification("before", "car"));

        SavingsGoalsService subject = BuildSubject(Username);

        await subject.AddSavingsGoalAsync(new SaveSavingsGoal
        {
            Name = "Car",
            Target = 10000m,
            Source = SavingsGoalSource.Tags,
            Saved = 1000m,
            TagIds = [Scenario.ClassificationMappings["car"]],
            TrackedFrom = new DateOnly(2026, 2, 1)
        }, CancellationToken);

        // Act
        SavingsGoal goal = (await subject.GetSavingsGoalsAsync(CancellationToken).ToListAsync(CancellationToken))
            .Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(goal.Saved).IsEqualTo(1300m);
            await Assert.That(goal.StartingAmount).IsEqualTo(1000m);
        }
    }

    [Test]
    public async Task GetSavingsGoalsAsync_TagsSavedSomewhereElse_CountsTheMoneyGoingOut()
    {
        // Arrange, paid out of the current account into a pot FinTrack can't see
        await SeedAccountsAsync(Username)
            .Do(s => s.ClassificationScenario.WithClassification("car", Username, "Car fund"))
            .Do(s => s.TransactionScenario.WithTransaction("paid-out", "savings",
                Moved(-200m, new DateTime(2026, 3, 2))))
            .Do(s => s.TransactionScenario.WithCustomClassification("paid-out", "car"));

        SavingsGoalsService subject = BuildSubject(Username);

        await subject.AddSavingsGoalAsync(new SaveSavingsGoal
        {
            Name = "Car",
            Target = 4000m,
            Source = SavingsGoalSource.Tags,
            Saved = 1000m,
            TagIds = [Scenario.ClassificationMappings["car"]],
            TrackedFrom = new DateOnly(2026, 2, 1),
            Direction = SavingsDirection.MoneyOut
        }, CancellationToken);

        // Act
        SavingsGoal goal = (await subject.GetSavingsGoalsAsync(CancellationToken).ToListAsync(CancellationToken))
            .Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(goal.Saved).IsEqualTo(1200m);
            await Assert.That(goal.Direction).IsEqualTo(SavingsDirection.MoneyOut);
        }
    }

    [Test]
    public async Task UpdateSavingsGoalAsync_FromAnAccountToTypedIn_FreesTheAccount()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        SavingsGoalsService subject = BuildSubject(Username);
        SavingsGoal goal = await subject.AddSavingsGoalAsync(Backed("savings"), CancellationToken);

        // Act
        SavingsGoal updated = await subject.UpdateSavingsGoalAsync(goal.Id,
            new SaveSavingsGoal { Name = "Car", Source = SavingsGoalSource.Manual, Saved = 50m }, CancellationToken);

        List<SavingsGoalAccount> accounts = await subject.GetSavingsAccountsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.Saved).IsEqualTo(50m);
            await Assert.That(updated.AccountId).IsNull();
            await Assert.That(accounts.All(static x => x.GoalId is null)).IsTrue();
        }
    }

    [Test]
    public async Task GetSavingsAccountsAsync_LeavesOutCards_AndSaysWhatEachBacks()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        SavingsGoalsService subject = BuildSubject(Username);
        SavingsGoal goal = await subject.AddSavingsGoalAsync(Backed("savings"), CancellationToken);

        // Act
        List<SavingsGoalAccount> accounts = await subject.GetSavingsAccountsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(accounts.Select(static x => x.Name)).IsEquivalentTo(["Current", "Rainy Day"]);
            await Assert.That(accounts.Single(static x => x.Name == "Rainy Day").GoalId).IsEqualTo(goal.Id);
        }
    }

    [Test]
    public async Task GetSavingsGoalHistoryAsync_AccountGoal_IsItsAccountsClosingBalances()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        Guid savingsId = Scenario.AccountMappings["savings"];
        Guid userId = Scenario.UserMappings[Username];

        await Scenario.Do(s => s.SavingsGoalScenario.WithSavingsGoal("car", Username, id =>
        {
            DomainSavingsGoal goal = new(id, "Car", 0, 0, 1000, null);
            goal.TrackAccount(savingsId);
            return goal;
        }));

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            context.BalanceSnapshots.Add(new BalanceSnapshot(userId, savingsId, new DateOnly(2026, 3, 13),
                new AccountBalance(200m, 200m, DateTime.UtcNow), BalanceSnapshotSource.Derived, isStale: false));

            context.BalanceSnapshots.Add(new BalanceSnapshot(userId, savingsId, new DateOnly(2026, 3, 14),
                new AccountBalance(250m, 250m, DateTime.UtcNow), BalanceSnapshotSource.Synced, isStale: false));

            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        List<BalancePoint> history = await BuildSubject(Username)
            .GetSavingsGoalHistoryAsync(Scenario.SavingsGoalMappings["car"], CancellationToken);

        // Assert
        await Assert.That(history.Select(static x => (x.Amount, x.IsDerived))).IsEquivalentTo(
            [(200m, true), (250m, false)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetSavingsGoalHistoryAsync_AnotherUsersGoal_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("theirs", OtherUsername, id =>
                new DomainSavingsGoal(id, "Theirs", 0, 0, 0, null)));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSubject(Username)
            .GetSavingsGoalHistoryAsync(Scenario.SavingsGoalMappings["theirs"], CancellationToken));
    }

    private Task<TestingScenario> SeedAccountsAsync(string username, decimal balance = 0m) =>
        Scenario.Do(s => s.UserScenario.WithUser(username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("savings", "bank", (userId, connectionId) =>
            {
                BankAccount account = new(userId, connectionId, "acc-savings", "SAVINGS", "Rainy Day", "GBP");
                account.UpdateBalance(balance, balance, DateTime.UtcNow);
                return account;
            }))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-card", "CREDIT_CARD", "Card", "GBP",
                    BankAccountKind.Card)));

    private SaveSavingsGoal Backed(string accountName) => new()
    {
        Name = "Car",
        Target = 10000m,
        Source = SavingsGoalSource.Account,
        AccountId = Scenario.AccountMappings[accountName]
    };

    private static TransactionDetails Moved(decimal amount, DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            OccurredAt = DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc),
            IsPending = false
        };

    private SavingsGoalsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<SavingsGoalsService>.Instance,
            new FixedTimeProvider(new DateTime(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc)));
}
