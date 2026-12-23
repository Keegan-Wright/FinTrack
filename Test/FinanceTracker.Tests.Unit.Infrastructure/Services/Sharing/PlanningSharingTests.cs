using System.Globalization;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Infrastructure.Calendar;
using FinanceTracker.Infrastructure.Classification;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ContractRolloverMode = FinanceTracker.Contracts.Budgets.RolloverMode;
using BudgetMonth = FinanceTracker.Domain.Budgeting.BudgetMonth;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;

/// <summary>
/// Sam's budgets, savings goals, calendar events and household seen by Alex. Sam spends £40 on groceries from their
/// own account and has a Holiday pot holding £300, which Sam shares with Alex. Alex shares Joint with Sam, and spends
/// £25 on groceries there.
/// </summary>
public class PlanningSharingTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    private static readonly DateTime Spent = DateTime.UtcNow.AddHours(-1);

    private ServiceProvider _services = null!;
    private Guid _linkId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        List<(Guid UserId, NotificationKind Kind, string Title)> raised = [];
        ServiceCollection services = new();
        services.AddCurrentUser();
        services.AddScoped<INotifier>(sp => new RecordingNotifier(sp.GetRequiredService<ICurrentUser>(), raised));
        services.AddTransferMatching(DbContextFactory);
        _services = services.BuildServiceProvider();

        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam))
            .Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-joint", "alex-bank", Named("Joint")))
            .Do(s => s.TransactionScenario.WithTransaction("alex-shop", "alex-joint", Details(-25m, "TESCO")))
            .Do(s => s.ClassificationScenario.WithClassification("alex-food", Alex, "Food"))
            .Do(s => s.BankConnectionScenario.WithConnection("sam-bank", Sam))
            .Do(s => s.BankAccountScenario.WithAccount("sam-current", "sam-bank", Named("Current")))
            .Do(s => s.BankAccountScenario.WithAccount("sam-pot", "sam-bank", Named("Holiday pot")))
            .Do(s => s.BankAccountScenario.WithBalance("sam-pot", new AccountBalance(300m, 300m, DateTime.UtcNow)))
            .Do(s => s.TransactionScenario.WithTransaction("sam-shop", "sam-current", Details(-40m, "ALDI")))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", Sam, "Groceries"));

        InviteOutcome sent = await Sharing(Sam).InviteAsync(new InviteToShare { Who = Alex }, CancellationToken);
        await Sharing(Alex).AcceptAsync(sent.Link!.Id, CancellationToken);
        _linkId = sent.Link.Id;

        await Sharing(Alex).ChangeAccountSharesAsync(_linkId, new ChangeAccountShares
        {
            Accounts = [new AccountShareChoice { AccountId = Account("alex-joint"), Mode = ShareMode.AllowChanges }]
        }, CancellationToken);

        await Sharing(Sam).ChangeAccountSharesAsync(_linkId, new ChangeAccountShares
        {
            Accounts = [new AccountShareChoice { AccountId = Account("sam-pot"), Mode = ShareMode.ReadOnly }]
        }, CancellationToken);
    }

    [After(Test)]
    public async Task TearDownAsync() => await _services.DisposeAsync();

    [Test]
    public async Task ABudget_CountsOnlyItsOwnersSpending_UntilShared_ThenTheHouseholds_TheSameForBoth()
    {
        // Arrange, Sam's groceries budget, and Sam's tag on Alex's shop on Joint, which Sam can change
        Budget budget = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Groceries", TagIds = [Tag("groceries")], MonthlyLimit = 400m,
            RolloverMode = ContractRolloverMode.None
        }, CancellationToken);

        await TagAsync(Sam, "sam-shop", "groceries");
        await TagAsync(Sam, "alex-shop", "groceries");
        decimal before = (await ThisMonthAsync(Sam)).Budgets.Single().Spent;

        // Act
        await ShareAsync(SharedItemKind.Budget, budget.Id, ShareMode.ReadOnly);

        // Assert
        BudgetStatus asSam = (await ThisMonthAsync(Sam)).Budgets.Single();
        BudgetStatus asAlex = (await ThisMonthAsync(Alex)).Budgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That(before).IsEqualTo(40m);
            await Assert.That((asSam.Spent, asSam.IsHousehold, asSam.SharedBy)).IsEqualTo((65m, true, (string?)null));

            await Assert.That((asAlex.Spent, asAlex.IsHousehold, asAlex.SharedBy, asAlex.CanChange))
                .IsEqualTo((65m, true, (string?)"Sam Taylor", false));
        }
    }

    [Test]
    public async Task ACarryingHouseholdBudget_SamTagsAlexsShopLastMonth_AlexSeesTheCarryOverWorkedOutAgain()
    {
        // Arrange, Sam's groceries budget from last month carrying what's left, shared, and an untagged £50 shop of
        // Alex's on Joint last month
        DateOnly thisMonth = DateOnly.FromDateTime(DateTime.UtcNow);
        DateOnly lastMonthDay = new DateOnly(thisMonth.Year, thisMonth.Month, 1).AddMonths(-1).AddDays(9);

        await Scenario
            .Do(s => s.TransactionScenario.WithTransaction("alex-old", "alex-joint", Details(-50m, "TESCO") with
            {
                OccurredAt = lastMonthDay.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc)
            }))
            .Do(s => s.BudgetScenario.WithBudget("sam-groceries", Sam, userId =>
                new DomainBudget(userId, "Groceries", [Tag("groceries")], [], 400m, BudgetMonth.Of(lastMonthDay),
                    DomainRolloverMode.CarryUnderspend)));

        await ShareAsync(SharedItemKind.Budget, Scenario.BudgetMappings["sam-groceries"], ShareMode.ReadOnly);
        decimal before = (await ThisMonthAsync(Alex)).Budgets.Single().CarriedIn;

        // Act
        await TagAsync(Sam, "alex-old", "groceries");

        // Assert
        decimal after = (await ThisMonthAsync(Alex)).Budgets.Single().CarriedIn;

        using (Assert.Multiple())
        {
            await Assert.That(before).IsEqualTo(400m);
            await Assert.That(after).IsEqualTo(350m);
        }
    }

    [Test]
    public async Task CarryingBudgets_AlexSwitchesToJustMeAndBack_SeesTheRightBudgetsAndCarryOversEachTime()
    {
        // Arrange, from last month Sam's shared groceries budget with £50 of Alex's shopping on Joint tagged, and
        // Alex's own eating out budget with nothing spent
        DateOnly thisMonth = DateOnly.FromDateTime(DateTime.UtcNow);
        DateOnly lastMonthDay = new DateOnly(thisMonth.Year, thisMonth.Month, 1).AddMonths(-1).AddDays(9);
        BudgetMonth lastMonth = BudgetMonth.Of(lastMonthDay);

        await Scenario
            .Do(s => s.TransactionScenario.WithTransaction("alex-old", "alex-joint", Details(-50m, "TESCO") with
            {
                OccurredAt = lastMonthDay.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc)
            }))
            .Do(s => s.BudgetScenario.WithBudget("sam-groceries", Sam, userId =>
                new DomainBudget(userId, "Groceries", [Tag("groceries")], [], 400m, lastMonth,
                    DomainRolloverMode.CarryUnderspend)))
            .Do(s => s.BudgetScenario.WithBudget("alex-eating-out", Alex, userId =>
                new DomainBudget(userId, "Eating out", [Tag("alex-food")], [], 200m, lastMonth,
                    DomainRolloverMode.CarryUnderspend)));

        await ShareAsync(SharedItemKind.Budget, Scenario.BudgetMappings["sam-groceries"], ShareMode.ReadOnly);
        await TagAsync(Sam, "alex-old", "groceries");

        // Act
        List<BudgetStatus> household = (await ThisMonthAsync(Alex)).Budgets;

        await Sharing(Alex).ChangeViewAsync(new ChangeSharingView { IncludeShared = false }, CancellationToken);
        List<BudgetStatus> justMe = (await ThisMonthAsync(Alex)).Budgets;

        await Sharing(Alex).ChangeViewAsync(new ChangeSharingView { IncludeShared = true }, CancellationToken);
        List<BudgetStatus> householdAgain = (await ThisMonthAsync(Alex)).Budgets;

        // Assert, each budget with what it carried in
        using (Assert.Multiple())
        {
            await Assert.That(CarryOvers(household)).IsEquivalentTo(["Eating out 200", "Groceries 350"]);
            await Assert.That(CarryOvers(justMe)).IsEquivalentTo(["Eating out 200"]);
            await Assert.That(CarryOvers(householdAgain)).IsEquivalentTo(["Eating out 200", "Groceries 350"]);
        }
    }

    [Test]
    public async Task ASharedBudget_ChangesAllowed_AlexEditsIt_OnlyWithSamsTagsSharedWithThem()
    {
        // Arrange
        Budget budget = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Groceries", TagIds = [Tag("groceries")], MonthlyLimit = 400m
        }, CancellationToken);

        await ShareAsync(SharedItemKind.Budget, budget.Id, ShareMode.AllowChanges);

        // Act
        Budget saved = await Budgets(Alex).UpdateBudgetAsync(budget.Id, new SaveBudget
        {
            Name = "Food shop", TagIds = [Tag("groceries")], MonthlyLimit = 450m
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((saved.Name, saved.SharedBy, saved.TagNames[Tag("groceries")]))
                .IsEqualTo(("Food shop", (string?)"Sam Taylor", "Groceries"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => Budgets(Alex).UpdateBudgetAsync(budget.Id,
                new SaveBudget { Name = "Food shop", TagIds = [Tag("alex-food")], MonthlyLimit = 450m },
                CancellationToken));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Budgets(Alex).DeleteBudgetAsync(budget.Id, CancellationToken));
        }
    }

    [Test]
    public async Task ASharedOneOffBudget_AlexChangesItsTotal_KeepsSamsGoalAimedAtItAndOutOfAlexsSight()
    {
        // Arrange
        DateOnly startsOn = DateOnly.FromDateTime(UtcClock.GetUtcNow().UtcDateTime).AddMonths(3);
        SaveBudget trip = new()
        {
            Name = "Trip away",
            TagIds = [Tag("groceries")],
            CreateSavingsGoal = true,
            OneOff = new OneOffBudget { StartsOn = startsOn, EndsOn = startsOn.AddDays(6), Total = 900m }
        };

        Budget budget = await Budgets(Sam).AddBudgetAsync(trip, CancellationToken);
        await ShareAsync(SharedItemKind.Budget, budget.Id, ShareMode.AllowChanges);
        OneOffBudgetStatus asAlex = (await Budgets(Alex).GetOneOffStatusesAsync(CancellationToken)).Single();

        // Act
        Budget saved = await Budgets(Alex).UpdateBudgetAsync(budget.Id, new SaveBudget
        {
            Name = "Trip away",
            TagIds = [Tag("groceries")],
            OneOff = new OneOffBudget { StartsOn = startsOn, EndsOn = startsOn.AddDays(6), Total = 1200m }
        }, CancellationToken);

        // Assert
        OneOffBudgetStatus asSam = (await Budgets(Sam).GetOneOffStatusesAsync(CancellationToken)).Single();
        SavingsGoal goal = await Goals(Sam).GetSavingsGoalsAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(asAlex.SavingsGoalName).IsNull();
            await Assert.That(asAlex.Saved).IsEqualTo(0m);
            await Assert.That(saved.SavingsGoalId).IsNull();
            await Assert.That(asSam.SavingsGoalId).IsEqualTo(goal.Id);
            await Assert.That(goal.Target).IsEqualTo(1200m);
        }
    }

    [Test]
    public async Task ASharedBudget_ReadOnly_AlexCantMoveMoneyToOrFromIt()
    {
        // Arrange
        Budget sams = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Groceries", TagIds = [Tag("groceries")], MonthlyLimit = 400m
        }, CancellationToken);

        Budget alexs = await Budgets(Alex).AddBudgetAsync(new SaveBudget
        {
            Name = "Fun", TagIds = [Tag("alex-food")], MonthlyLimit = 100m
        }, CancellationToken);

        await ShareAsync(SharedItemKind.Budget, sams.Id, ShareMode.ReadOnly);

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.ThrowsAsync<NotFoundException>(() => Budgets(Alex).MoveMoneyAsync(
                new MoveBudgetMoney { FromBudgetId = alexs.Id, ToBudgetId = sams.Id, Amount = 20m },
                CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() => Budgets(Alex).MoveMoneyAsync(
                new MoveBudgetMoney { FromBudgetId = sams.Id, ToBudgetId = alexs.Id, Amount = 20m },
                CancellationToken));
        }
    }

    [Test]
    public async Task ASharedBudget_ChangesAllowed_AlexMovesMoneyToIt_AndSamSeesWhoFromAnotherBudget()
    {
        // Arrange
        Budget sams = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Groceries", TagIds = [Tag("groceries")], MonthlyLimit = 400m
        }, CancellationToken);

        Budget alexs = await Budgets(Alex).AddBudgetAsync(new SaveBudget
        {
            Name = "Fun", TagIds = [Tag("alex-food")], MonthlyLimit = 100m
        }, CancellationToken);

        await ShareAsync(SharedItemKind.Budget, sams.Id, ShareMode.AllowChanges);

        // Act
        await Budgets(Alex).MoveMoneyAsync(
            new MoveBudgetMoney { FromBudgetId = alexs.Id, ToBudgetId = sams.Id, Amount = 20m }, CancellationToken);

        // Assert, Sam doesn't see Alex's Fun budget, so neither its name nor undoing the move
        BudgetMonthOverview asSam = await ThisMonthAsync(Sam);
        BudgetMove move = asSam.Moves.Single();

        using (Assert.Multiple())
        {
            await Assert.That(asSam.Budgets.Single().Available).IsEqualTo(420m);

            await Assert.That((move.FromBudgetName, move.ToBudgetName, move.MovedBy, move.CanUndo))
                .IsEqualTo(("Another budget", "Groceries", (string?)"Alex Smith", false));

            await Assert.ThrowsAsync<NotFoundException>(() => Budgets(Sam).UndoMoveAsync(move.Id, CancellationToken));
        }
    }

    [Test]
    public async Task AGoalTrackingASharedAccount_GoesWithIt_AndAlexCantChangeWhatItTracks()
    {
        // Arrange
        SavingsGoal goal = await Goals(Sam).AddSavingsGoalAsync(new SaveSavingsGoal
        {
            Name = "Holiday", Target = 1_000m, Source = SavingsGoalSource.Account, AccountId = Account("sam-pot")
        }, CancellationToken);

        await Sharing(Sam).ChangeAccountSharesAsync(_linkId, new ChangeAccountShares
        {
            Accounts = [new AccountShareChoice { AccountId = Account("sam-pot"), Mode = ShareMode.AllowChanges }]
        }, CancellationToken);

        // Act
        List<SavingsGoal> alexs = await Goals(Alex).GetSavingsGoalsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        SavingsGoal renamed = await Goals(Alex).UpdateSavingsGoalAsync(goal.Id, new SaveSavingsGoal
        {
            Name = "Summer", Target = 1_200m, Source = SavingsGoalSource.Account, AccountId = Account("sam-pot")
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(alexs.Select(static x => (x.Name, x.Saved, x.SharedBy, x.AccountName)))
                .IsEquivalentTo([("Holiday", 300m, (string?)"Sam Taylor", (string?)"Holiday pot")]);

            await Assert.That((renamed.Name, renamed.Target)).IsEqualTo(("Summer", 1_200m));

            await Assert.ThrowsAsync<InvalidOperationException>(() => Goals(Alex).UpdateSavingsGoalAsync(goal.Id,
                new SaveSavingsGoal { Name = "Summer", Target = 1_200m, Source = SavingsGoalSource.Manual },
                CancellationToken));

            await Assert.That(await Goals(Alex).DeleteSavingsGoalAsync(goal.Id, CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task AnEvent_SharedReadOnly_ShowsForAlex_ButAlexCantChangeIt()
    {
        // Arrange
        CalendarEvent birthday = await Calendar(Sam).AddEventAsync(new SaveCalendarEvent
        {
            Title = "Mum's birthday", Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20),
            Recurrence = EventRecurrence.Yearly
        }, CancellationToken);

        // Act
        await ShareAsync(SharedItemKind.CalendarEvent, birthday.Id, ShareMode.ReadOnly);

        // Assert
        List<CalendarEvent> alexs = await Calendar(Alex).GetEventsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(alexs.Select(static x => (x.Title, x.SharedBy, x.CanChange)))
                .IsEquivalentTo([("Mum's birthday", (string?)"Sam Taylor", false)]);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Calendar(Alex).UpdateEventAsync(birthday.Id,
                new SaveCalendarEvent
                {
                    Title = "Mum", Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20),
                    Recurrence = EventRecurrence.Yearly
                }, CancellationToken));
        }
    }

    [Test]
    public async Task AHouseholdMember_LinkedToSam_TakesTheirName_AndEndingTheLinkKeepsThemUnlinked()
    {
        // Arrange
        HouseholdMember partner = await Household(Alex).AddHouseholdMemberAsync(new AddHouseholdMember
        {
            FirstName = "My", LastName = "Partner", MonthlyIncome = 30_000m
        }, CancellationToken);

        // Act
        HouseholdMember linked = await Household(Alex).LinkHouseholdMemberAsync(partner.Id,
            new LinkHouseholdMember { LinkId = _linkId }, CancellationToken);

        await Sharing(Sam).EndAsync(_linkId, CancellationToken);

        // Assert
        HouseholdMember after = (await Household(Alex).GetHouseholdMembersAsync(CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        using (Assert.Multiple())
        {
            await Assert.That((linked.FirstName, linked.LastName, linked.LinkedUsername, linked.MonthlyIncome))
                .IsEqualTo(("Sam", "Taylor", (string?)Sam, (decimal?)30_000m));

            await Assert.That((after.FirstName, after.LinkedUserId)).IsEqualTo(("Sam", (Guid?)null));
        }
    }

    [Test]
    public async Task AHouseholdMember_CantBeLinkedThroughALinkThatIsntTheirs()
    {
        HouseholdMember partner = await Household(Alex).AddHouseholdMemberAsync(new AddHouseholdMember
        {
            FirstName = "My", LastName = "Partner", MonthlyIncome = 0m
        }, CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Household(Alex).LinkHouseholdMemberAsync(
            partner.Id, new LinkHouseholdMember { LinkId = Guid.NewGuid() }, CancellationToken));
    }

    [Test]
    public async Task SamsOwnBudget_OnAlexsJointSharedWithThem_CountsAlexsSpendingThere()
    {
        // Arrange
        Budget budget = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Joint", AccountIds = [Account("alex-joint")], MonthlyLimit = 1500m
        }, CancellationToken);

        // Act
        BudgetStatus status = (await ThisMonthAsync(Sam)).Budgets.Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((status.Spent, status.IsHousehold)).IsEqualTo((25m, false));
            await Assert.That(budget.AccountNames[Account("alex-joint")]).IsEqualTo("Joint · Alex Smith's");
        }
    }

    [Test]
    public async Task ASharedBudget_ChangesAllowed_AlexChoosesOnlyAccountsTheyBothSee()
    {
        // Arrange, an account only Alex sees, and Sam's budget on an account only Sam sees
        await Scenario.Do(s => s.BankAccountScenario.WithAccount("alex-private", "alex-bank", Named("Private")));

        Budget budget = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Current", AccountIds = [Account("sam-current")], MonthlyLimit = 900m
        }, CancellationToken);

        await ShareAsync(SharedItemKind.Budget, budget.Id, ShareMode.AllowChanges);

        // Act
        Budget asAlex = await Budgets(Alex).GetBudgetAsync(budget.Id, CancellationToken);

        Budget saved = await Budgets(Alex).UpdateBudgetAsync(budget.Id, new SaveBudget
        {
            Name = "Current", AccountIds = [Account("sam-current"), Account("alex-joint")], MonthlyLimit = 900m
        }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(asAlex.AccountChoices.Keys).IsEquivalentTo(
                [Account("alex-joint"), Account("sam-pot"), Account("sam-current")]);

            await Assert.That(saved.AccountIds).IsEquivalentTo([Account("sam-current"), Account("alex-joint")]);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Budgets(Alex).UpdateBudgetAsync(budget.Id,
                new SaveBudget { Name = "Current", AccountIds = [Account("alex-private")], MonthlyLimit = 900m },
                CancellationToken));
        }
    }

    [Test]
    [Arguments(ShareMode.ReadOnly)]
    [Arguments(ShareMode.AllowChanges)]
    public async Task ASharedBudget_OnAnAccountThatIsntShared_NeverNamesIt(ShareMode mode)
    {
        // Arrange, Sam shares Holiday pot and not Current
        Budget budget = await Budgets(Sam).AddBudgetAsync(new SaveBudget
        {
            Name = "Both", AccountIds = [Account("sam-current"), Account("sam-pot")], MonthlyLimit = 900m
        }, CancellationToken);

        await ShareAsync(SharedItemKind.Budget, budget.Id, mode);

        // Act
        Budget asAlex = await Budgets(Alex).GetBudgetsAsync(CancellationToken).SingleAsync(CancellationToken);
        Budget asSam = await Budgets(Sam).GetBudgetAsync(budget.Id, CancellationToken);

        // Assert, its owner still sees both names
        using (Assert.Multiple())
        {
            await Assert.That(asAlex.Name).IsEqualTo("Both");
            await Assert.That(asAlex.AccountNames[Account("sam-current")]).IsEqualTo("A private account");
            await Assert.That(asAlex.AccountNames[Account("sam-pot")]).IsEqualTo("Holiday pot · Sam Taylor's");
            await Assert.That(asAlex.AccountChoices.Values).DoesNotContain("Current");

            await Assert.That(asAlex.AccountChoices.ContainsKey(Account("sam-current")))
                .IsEqualTo(mode == ShareMode.AllowChanges);

            await Assert.That(asSam.AccountNames[Account("sam-current")]).IsEqualTo("Current");
        }
    }

    [Test]
    public async Task GetAccountsAsync_SamsOwnAndThoseSharedWithThem_ByName()
    {
        // Act
        List<BudgetAccount> accounts = await Budgets(Sam).GetAccountsAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Select(static x => x.Name)).IsEquivalentTo(
            ["Current", "Holiday pot", "Joint · Alex Smith's"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    private Task<LinkShares> ShareAsync(SharedItemKind kind, Guid id, ShareMode mode) =>
        Sharing(Sam).ChangeItemSharesAsync(_linkId, new ChangeItemShares
        {
            Items = [new ItemShareChoice { Kind = kind, ItemId = id, Mode = mode }]
        }, CancellationToken);

    private Task TagAsync(string username, string transaction, string tag) =>
        Classifications(username).AddCustomClassificationsToTransactionAsync(new AddCustomClassificationsToTransaction
        {
            TransactionId = Scenario.TransactionMappings[transaction],
            Classifications = [new SelectedCustomClassification { ClassificationId = Tag(tag) }]
        }, CancellationToken);

    private Task<BudgetMonthOverview> ThisMonthAsync(string username)
    {
        DateTime now = DateTime.UtcNow;

        return Budgets(username).GetMonthAsync(now.Year, now.Month, CancellationToken);
    }

    private static Func<Guid, Guid, BankAccount> Named(string name) => (userId, connectionId) =>
        new BankAccount(userId, connectionId, $"ext-{name}", "TRANSACTION", name, "GBP");

    private static TransactionDetails Details(decimal amount, string description) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Description = description,
            Type = TransactionType.Debit,
            Currency = "GBP",
            OccurredAt = Spent,
            IsPending = false,
            LabelledAsTransfer = false,
            Metadata = TransactionMetadata.None
        };

    // UTC, as the seeded days are, so the month doesn't depend on the machine's time zone
    private static FixedTimeProvider UtcClock => new(DateTime.UtcNow);

    /// <summary>
    /// Each budget's name and what it carried in.
    /// </summary>
    private static List<string> CarryOvers(List<BudgetStatus> budgets) =>
        budgets.Select(static x => string.Create(CultureInfo.InvariantCulture, $"{x.Name} {x.CarriedIn:0.##}"))
            .ToList();

    private Guid Account(string name) => Scenario.AccountMappings[name];

    private Guid Tag(string name) => Scenario.ClassificationMappings[name];

    private AccountScope Scope(string username) => new(CurrentUserFor(username));

    private BudgetsService Budgets(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<BudgetsService>.Instance, UtcClock,
            Goals(username), ResultCache);

    private SavingsGoalsService Goals(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<SavingsGoalsService>.Instance,
            UtcClock);

    private CalendarService Calendar(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<CalendarService>.Instance, UtcClock,
            Goals(username),
            new DebtsService(CurrentUserFor(username), DbContextFactory, NullLogger<DebtsService>.Instance,
                UtcClock, Scope(username)),
            Scope(username));

    private HouseholdMemberService Household(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<HouseholdMemberService>.Instance,
            new TransferMatchingService(CurrentUserFor(username), DbContextFactory,
                NullLogger<TransferMatchingService>.Instance, UtcClock, TestMetrics.Unobserved),
            new AccountScope(CurrentUserFor(username)));

    private ClassificationService Classifications(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ClassificationService>.Instance, Scope(username),
            UtcClock);

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
