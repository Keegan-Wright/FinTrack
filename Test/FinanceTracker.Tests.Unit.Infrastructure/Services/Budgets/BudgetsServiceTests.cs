using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainHouseholdMember = FinanceTracker.Domain.Household.HouseholdMember;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;
using RolloverMode = FinanceTracker.Contracts.Budgets.RolloverMode;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Budgets;

public class BudgetsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    /// <summary>
    /// Midday mid-March, far enough from a month's edge that the machine's time zone doesn't matter.
    /// </summary>
    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly BudgetMonth January = new(2026, 1);
    private static readonly BudgetMonth February = new(2026, 2);
    private static readonly BudgetMonth March = new(2026, 3);

    [Test]
    public async Task AddBudgetAsync_RunsFromThisMonth()
    {
        // Arrange
        await SeedAsync(Username);

        // Act
        Budget added = await BuildSubject(Username).AddBudgetAsync(Groceries(400m), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.MonthlyLimit).IsEqualTo(400m);
            await Assert.That(added.Limits.Single().From).IsEqualTo(March.FirstDay);
            await Assert.That(added.RolloverMode).IsEqualTo(RolloverMode.CarryUnderspend);
        }
    }

    [Test]
    public async Task AddBudgetAsync_AnotherUsersTag_Throws()
    {
        // Arrange
        await SeedAsync(Username);
        await SeedAsync(OtherUsername, "theirs");
        SaveBudget budget = Groceries(400m);
        budget.TagIds = [Scenario.ClassificationMappings["theirs"]];

        // Act & Assert
        await Assert.That(async () => await BuildSubject(Username).AddBudgetAsync(budget, CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task UpdateBudgetAsync_NewLimit_AppliesFromThisMonthOnly()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, January)));

        BudgetsService subject = BuildSubject(Username);

        // Act
        Budget updated = await subject.UpdateBudgetAsync(Scenario.BudgetMappings["groceries"], Groceries(500m),
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.MonthlyLimit).IsEqualTo(500m);

            await Assert.That(updated.Limits.Select(static x => (x.From, x.Amount))).IsEquivalentTo(
                [(January.FirstDay, 400m), (March.FirstDay, 500m)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetMonthAsync_ThisMonth_ShowsSpendingAndWhatNoBudgetCovers()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, March)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                Spend(-30m, new DateTime(2026, 3, 5, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "shopping"))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "main",
                Spend(-4.5m, new DateTime(2026, 3, 6, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main",
                Spend(2000m, new DateTime(2026, 3, 1, 12, 0, 0))));

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        BudgetStatus groceries = overview.Budgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That(overview.IsCurrent).IsTrue();
            await Assert.That(groceries.Spent).IsEqualTo(30m);
            await Assert.That(groceries.Remaining).IsEqualTo(370m);
            await Assert.That(overview.Unbudgeted).IsEqualTo(4.5m);
        }
    }

    [Test]
    public async Task GetMonthAsync_PaidOnTheLastWorkingDay_RunsFromPayToPay()
    {
        // Arrange, paid Friday 27 Feb, so March runs to the day before the next pay on Tuesday 31 March
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, February)))
            .Do(s => s.TransactionScenario.WithTransaction("after-pay", "main",
                Spend(-30m, new DateTime(2026, 2, 28, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("after-pay", "shopping"))
            .Do(s => s.TransactionScenario.WithTransaction("before-pay", "main",
                Spend(-20m, new DateTime(2026, 2, 26, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("before-pay", "shopping"));

        await Scenario.Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "main",
            new DateOnly(2026, 1, 30), new DateOnly(2026, 2, 27)));

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(overview.IsCurrent).IsTrue();
            await Assert.That(overview.Start).IsEqualTo(new DateOnly(2026, 2, 27));
            await Assert.That(overview.End).IsEqualTo(new DateOnly(2026, 3, 30));
            await Assert.That(overview.Budgets.Single().Spent).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task GetMonthAsync_PastMonth_UsesItsOwnLimitAndCarriesOver()
    {
        // Arrange, £100 of £400 spent in January, the limit raised to £500 from February
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId =>
            {
                DomainBudget budget = DomainGroceries(userId, January);
                budget.ChangeLimit(500m, February);
                return budget;
            }))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                Spend(-100m, new DateTime(2026, 1, 10, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "shopping"));

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 2, CancellationToken);

        // Assert
        BudgetStatus groceries = overview.Budgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That(overview.IsCurrent).IsFalse();
            await Assert.That(groceries.Limit).IsEqualTo(500m);
            await Assert.That(groceries.CarriedIn).IsEqualTo(300m);
            await Assert.That(groceries.Available).IsEqualTo(800m);
        }
    }

    [Test]
    public async Task GetMonthAsync_AskedAgain_TakesTheFinishedMonthsFromTheCache()
    {
        // Arrange, £100 of £400 spent in January, then the shop removed where the app wouldn't see it
        await SeedCarryingFromJanuaryAsync();
        BudgetsService subject = BuildSubject(Username);
        BudgetStatus first = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        IDbContextFactory<FinanceTrackerContext> unseen = CreateDbContextFactory(ColumnEncryptionService);
        await RemoveShopAsync(unseen);

        // Act
        BudgetStatus again = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first.CarriedIn).IsEqualTo(700m);
            await Assert.That(again.CarriedIn).IsEqualTo(700m);
        }
    }

    [Test]
    public async Task GetMonthAsync_FinishedMonthChanged_WorksTheCarryOverOutAgain()
    {
        // Arrange, £100 of £400 spent in January
        await SeedCarryingFromJanuaryAsync();
        BudgetsService subject = BuildSubject(Username);
        BudgetStatus first = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        // Act
        await RemoveShopAsync(DbContextFactory);
        BudgetStatus again = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first.CarriedIn).IsEqualTo(700m);
            await Assert.That(again.CarriedIn).IsEqualTo(800m);
        }
    }

    [Test]
    public async Task GetMonthAsync_OverspentMonthFromTheCache_CarriesTheOverspend()
    {
        // Arrange, £450 of £400 spent in January, £120 in February, and a pending £30 shop this month
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId =>
                new DomainBudget(userId, "Groceries", [Scenario.ClassificationMappings["shopping"]], [], 400m,
                    January, DomainRolloverMode.CarryBoth)))
            .Do(s => s.TransactionScenario.WithTransaction("january", "main",
                Spend(-450m, new DateTime(2026, 1, 10, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithTransaction("february", "main",
                Spend(-120m, new DateTime(2026, 2, 10, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithTransaction("march", "main",
                Spend(-30m, new DateTime(2026, 3, 10, 12, 0, 0)) with { IsPending = true }))
            .Do(s => s.TransactionScenario.WithCustomClassification("january", "shopping"))
            .Do(s => s.TransactionScenario.WithCustomClassification("february", "shopping"))
            .Do(s => s.TransactionScenario.WithCustomClassification("march", "shopping"));

        BudgetsService subject = BuildSubject(Username);
        await subject.GetMonthAsync(2026, 3, CancellationToken);

        // Act
        BudgetStatus cached = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cached.CarriedIn).IsEqualTo(230m);
            await Assert.That(cached.Available).IsEqualTo(630m);
            await Assert.That(cached.Spent).IsEqualTo(30m);
            await Assert.That(cached.Pending).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task GetMonthAsync_IgnoringTheViewAfterJustMe_DoesntReuseWhatJustMeWorkedOut()
    {
        // Arrange, £100 spent in January that Sam's one-off budget keeps out of groceries, unless Just me hides it
        await SeedAsync(Username)
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("sam", Username,
                static userId => new DomainHouseholdMember(userId, "Sam", "Example", 1000m)))
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, January)))
            .Do(s => s.BudgetScenario.WithBudget("party", Username, SamsParty))
            .Do(s => s.TransactionScenario.WithTransaction("january", "main",
                Spend(-100m, new DateTime(2026, 1, 10, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("january", "shopping"));

        await ChooseJustMeAsync();
        BudgetsService subject = BuildSubject(Username);

        // Act
        BudgetStatus justMe = (await subject.GetMonthAsync(2026, 3, CancellationToken)).Budgets.Single();

        BudgetStatus everyone = (await subject.GetMonthAsync(2026, 3, ignoreView: true, CancellationToken))
            .Budgets.Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(justMe.CarriedIn).IsEqualTo(700m);
            await Assert.That(everyone.CarriedIn).IsEqualTo(800m);
        }
    }

    [Test]
    public async Task GetMonthAsync_BeforeABudgetStarted_LeavesItOut()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, March)));

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 2, CancellationToken);

        // Assert
        await Assert.That(overview.Budgets).IsEmpty();
    }

    [Test]
    public async Task GetBudgetsAsync_OnlyTheUsers_ByName()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("travel", Username, userId => Named(userId, "Travel")))
            .Do(s => s.BudgetScenario.WithBudget("food", Username, userId => Named(userId, "Food")));

        await SeedAsync(OtherUsername, "theirs")
            .Do(s => s.BudgetScenario.WithBudget("theirs", OtherUsername));

        // Act
        List<Budget> budgets = await BuildSubject(Username).GetBudgetsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(budgets.Select(static x => x.Name)).IsEquivalentTo(["Food", "Travel"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task DeleteBudgetAsync_AnotherUsersBudget_Throws()
    {
        // Arrange
        await SeedAsync(Username);

        await SeedAsync(OtherUsername, "theirs")
            .Do(s => s.BudgetScenario.WithBudget("theirs", OtherUsername));

        // Act & Assert
        await Assert.That(async () => await BuildSubject(Username)
                .DeleteBudgetAsync(Scenario.BudgetMappings["theirs"], CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task AddBudgetAsync_AnAccountWithoutTags_CoversItAndNamesIt()
    {
        // Arrange
        await SeedAsync(Username);

        // Act
        Budget added = await BuildSubject(Username).AddBudgetAsync(MainAccount(1500m), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.TagIds).IsEmpty();
            await Assert.That(added.AccountIds).IsEquivalentTo([Scenario.AccountMappings["main"]]);
            await Assert.That(added.AccountNames.Keys).IsEquivalentTo([Scenario.AccountMappings["main"]]);
        }
    }

    [Test]
    public async Task AddBudgetAsync_AnAccountTheyDontSee_Throws()
    {
        // Arrange
        await SeedAsync(Username);
        await SeedAsync(OtherUsername, "theirs");
        SaveBudget budget = MainAccount(1500m);
        budget.AccountIds = [Scenario.AccountMappings[$"{OtherUsername}-main"]];

        // Act & Assert
        await Assert.That(async () => await BuildSubject(Username).AddBudgetAsync(budget, CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task UpdateBudgetAsync_FromTagsToAnAccount_CoversTheAccountOnly()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, January)));

        // Act
        Budget updated = await BuildSubject(Username).UpdateBudgetAsync(Scenario.BudgetMappings["groceries"],
            MainAccount(1500m), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.TagIds).IsEmpty();
            await Assert.That(updated.AccountIds).IsEquivalentTo([Scenario.AccountMappings["main"]]);
        }
    }

    [Test]
    public async Task GetMonthAsync_AnAccountBudget_CountsItsSpendingAndNothingIsLeftUnbudgeted()
    {
        // Arrange, untagged spending and a salary on the account
        await SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("main", Username, userId =>
                new DomainBudget(userId, "Main account", [], [Scenario.AccountMappings["main"]], 1500m, March,
                    DomainRolloverMode.None)))
            .Do(s => s.TransactionScenario.WithTransaction("cafe", "main",
                Spend(-4.5m, new DateTime(2026, 3, 6, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                Spend(-30m, new DateTime(2026, 3, 5, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "main",
                Spend(2000m, new DateTime(2026, 3, 1, 12, 0, 0))));

        // Act
        BudgetMonthOverview overview = await BuildSubject(Username).GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(overview.Budgets.Single().Spent).IsEqualTo(34.5m);
            await Assert.That(overview.Unbudgeted).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task AddBudgetAsync_CountingTransfersOut_SavesItAndCountsMoneyMovedOut()
    {
        // Arrange, £200 moved from the main account to another of theirs, matched as a transfer
        await SeedAsync(Username)
            .Do(s => s.BankAccountScenario.WithAccount("spending", $"{Username}-bank"))
            .Do(s => s.TransactionScenario.WithTransaction("move", "main",
                Spend(-200m, new DateTime(2026, 3, 5, 12, 0, 0))));

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Guid moveId = Scenario.TransactionMappings["move"];
            BankTransaction move = await context.BankTransactions.SingleAsync(x => x.Id == moveId, CancellationToken);

            move.DecideTransfer(TransferInfo.Matched(TransferReason.OwnAccountReference, null,
                Scenario.AccountMappings["spending"], Now));

            await context.SaveChangesAsync(CancellationToken);
        }

        SaveBudget budget = MainAccount(1500m);
        budget.CountsTransfersOut = true;
        BudgetsService subject = BuildSubject(Username);

        // Act
        Budget added = await subject.AddBudgetAsync(budget, CancellationToken);
        BudgetMonthOverview overview = await subject.GetMonthAsync(2026, 3, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.CountsTransfersOut).IsTrue();
            await Assert.That(overview.Budgets.Single().Spent).IsEqualTo(200m);
            await Assert.That(overview.Unbudgeted).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task AddBudgetAsync_CountingTransfersOutWithoutAccounts_LeavesItOff()
    {
        // Arrange
        await SeedAsync(Username);
        SaveBudget budget = Groceries(400m);
        budget.CountsTransfersOut = true;

        // Act
        Budget added = await BuildSubject(Username).AddBudgetAsync(budget, CancellationToken);

        // Assert
        await Assert.That(added.CountsTransfersOut).IsFalse();
    }

    [Test]
    public async Task GetBudgetsAsync_AnAccountRemoved_HasNoNameForIt()
    {
        // Arrange
        await SeedAsync(Username)
            .Do(s => s.BankAccountScenario.WithAccount("old", $"{Username}-bank"))
            .Do(s => s.BudgetScenario.WithBudget("both", Username, userId =>
                new DomainBudget(userId, "Both", [],
                    [Scenario.AccountMappings["main"], Scenario.AccountMappings["old"]],
                    1500m, March, DomainRolloverMode.None)));

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Guid oldId = Scenario.AccountMappings["old"];
            await context.BankAccounts.Where(x => x.Id == oldId).ExecuteDeleteAsync(CancellationToken);
        }

        // Act
        Budget budget = await BuildSubject(Username).GetBudgetsAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(budget.AccountIds.Count).IsEqualTo(2);
            await Assert.That(budget.AccountNames.Keys).IsEquivalentTo([Scenario.AccountMappings["main"]]);
        }
    }

    private Task<TestingScenario> SeedAsync(string username, string tagName = "shopping") =>
        Scenario.Do(s => s.UserScenario.WithUser(username))
            .Do(s => s.BankConnectionScenario.WithConnection($"{username}-bank", username))
            .Do(s => s.BankAccountScenario.WithAccount(username == Username ? "main" : $"{username}-main",
                $"{username}-bank"))
            .Do(s => s.ClassificationScenario.WithClassification(tagName, username, "Shopping"));

    /// <summary>
    /// The user's groceries budget from January carrying what's left, and £100 of shopping in January.
    /// </summary>
    private Task<TestingScenario> SeedCarryingFromJanuaryAsync() =>
        SeedAsync(Username)
            .Do(s => s.BudgetScenario.WithBudget("groceries", Username, userId => DomainGroceries(userId, January)))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                Spend(-100m, new DateTime(2026, 1, 10, 12, 0, 0))))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "shopping"));

    /// <summary>
    /// Removes the January shop through <paramref name="contexts"/>.
    /// </summary>
    private async Task RemoveShopAsync(IDbContextFactory<FinanceTrackerContext> contexts)
    {
        await using FinanceTrackerContext context = await contexts.CreateDbContextAsync(CancellationToken);
        Guid shopId = Scenario.TransactionMappings["shop"];

        BankTransaction shop = await context.BankTransactions.SingleAsync(x => x.Id == shopId, CancellationToken);
        context.BankTransactions.Remove(shop);
        await context.SaveChangesAsync(CancellationToken);
    }

    private SaveBudget Groceries(decimal limit) => new()
    {
        Name = "Groceries",
        TagIds = [Scenario.ClassificationMappings["shopping"]],
        MonthlyLimit = limit,
        RolloverMode = RolloverMode.CarryUnderspend
    };

    private SaveBudget MainAccount(decimal limit) => new()
    {
        Name = "Main account",
        AccountIds = [Scenario.AccountMappings["main"]],
        MonthlyLimit = limit,
        RolloverMode = RolloverMode.None
    };

    private DomainBudget DomainGroceries(Guid userId, BudgetMonth from) =>
        new(userId, "Groceries", [Scenario.ClassificationMappings["shopping"]], [], 400m, from,
            DomainRolloverMode.CarryUnderspend);

    /// <summary>
    /// A one-off budget of Sam's for January, keeping what it counts out of monthly ones.
    /// </summary>
    private DomainBudget SamsParty(Guid userId)
    {
        DomainBudget party = new(userId, "Sam's party", [Scenario.ClassificationMappings["shopping"]], [],
            new OneOffBudgetDetails(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), new DateOnly(2026, 1, 1),
                500m, keepsOutOfMonthly: true));

        party.BelongTo(Scenario.HouseholdMemberMappings["sam"]);

        return party;
    }

    private async Task ChooseJustMeAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SharingSettings settings = new(Scenario.UserMappings[Username]);
        settings.ShowShared(false);
        context.SharingSettings.Add(settings);
        await context.SaveChangesAsync(CancellationToken);
    }

    private static DomainBudget Named(Guid userId, string name)
    {
        DomainBudget budget = new BudgetFaker(userId).Generate();
        budget.Rename(name);

        return budget;
    }

    private static TransactionDetails Spend(decimal amount, DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            // Money in a purchase would be a refund, so income is categorised as the bank would
            Category = amount < 0 ? "PURCHASE" : "CREDIT",
            OccurredAt = DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc),
            IsPending = false,
            LabelledAsTransfer = false
        };

    private BudgetsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<BudgetsService>.Instance,
            new FixedTimeProvider(Now), Substitute.For<ISavingsGoalsService>(), ResultCache);
}
