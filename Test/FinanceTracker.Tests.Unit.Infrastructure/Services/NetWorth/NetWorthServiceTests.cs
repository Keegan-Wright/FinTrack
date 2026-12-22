using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using DomainNetWorthSnapshot = FinanceTracker.Domain.NetWorth.NetWorthSnapshot;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.NetWorth;

public class NetWorthServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task GetNetWorthAsync_ListsTheRangeAndHowItsChangedThisMonthAndYear()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        await AddBalancesAsync("current",
            (new DateOnly(2025, 12, 31), 1000m, false),
            (new DateOnly(2026, 2, 28), 1500m, true),
            (new DateOnly(2026, 3, 10), 1800m, false));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(new DateOnly(2026, 3, 1),
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points.Select(static x => x.Date)).IsEquivalentTo([new DateOnly(2026, 3, 10)]);
            await Assert.That(history.Points[0].NetWorth).IsEqualTo(1800m);
            await Assert.That(history.ChangeThisMonth).IsEqualTo(300m);
            await Assert.That(history.ChangeThisYear).IsEqualTo(800m);
        }
    }

    [Test]
    public async Task GetNetWorthAsync_AllOfIt_MarksTheDaysWorkedOut()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 9), 900m, true),
            (new DateOnly(2026, 3, 10), 1000m, false));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points.Select(static x => x.IsDerived)).IsEquivalentTo([true, false],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(history.ChangeThisMonth).IsNull();
        }
    }

    [Test]
    public async Task GetNetWorthAsync_NoHistory_IsEmpty()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points).IsEmpty();
            await Assert.That(history.Breakdown).IsEmpty();
        }
    }

    [Test]
    public async Task GetNetWorthAsync_BreaksTodayDownIntoAccountsCardsAndDebts()
    {
        // Arrange
        await SeedAccountsAsync(Username)
            .Do(s => s.DebtScenario.WithDebt("loan", Username, userId =>
                new Debt(userId, "Car loan", null, 900m, new DateOnly(2026, 1, 1), 0m, 100m)));

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 500m, false));
        await AddBalancesAsync("card", (new DateOnly(2026, 3, 10), -40m, false));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        await Assert.That(history.Breakdown.Select(static x => (x.Name, x.Kind, x.Amount))).IsEquivalentTo(
            [
                ("Car loan", NetWorthItemKind.Debt, -900m), ("Current", NetWorthItemKind.Account, 500m),
                ("Card", NetWorthItemKind.Card, -40m)
            ],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetNetWorthAsync_AccountInAnotherCurrency_ListsItApart()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        await SeedAccountsAsync(Username)
            .Do(s => s.BankAccountScenario.WithAccount("euros", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-euros", "TRANSACTION", "Euros", "EUR")));

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 500m, false));
        await AddBalancesAsync("euros", (new DateOnly(2026, 3, 10), 300m, false));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Breakdown.Select(static x => x.Name)).IsEquivalentTo(["Current"]);

            await Assert.That(history.InOtherCurrencies.Select(static x => (x.Name, x.Amount, x.Currency)))
                .IsEquivalentTo([("Euros", 300m, (string?)"EUR")]);
        }
    }

    [Test]
    [Arguments(false, -400.0, new[] { "Car loan", "Phone contract", "Current" })]
    [Arguments(true, 440.0, new[] { "Phone contract", "Current" })]
    public async Task GetNetWorthAsync_JustMe_LeavesOutDebtsThatBelongToSomeoneElse(bool justMe, double expected,
        string[] names)
    {
        // Arrange, Sam's car loan and the user's own phone contract, both already taken off the stored total
        await SeedAccountsAsync(Username)
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("sam", Username,
                static userId => new HouseholdMember(userId, "Sam", "Example", 1000m)))
            .Do(s => s.DebtScenario.WithDebt("loan", Username, userId =>
                OwnedBy(new Debt(userId, "Car loan", null, 840m, new DateOnly(2026, 1, 1), 0m, 100m), "sam")))
            .Do(s => s.DebtScenario.WithDebt("phone", Username, userId =>
                OwnedBy(new Debt(userId, "Phone contract", null, 60m, new DateOnly(2026, 1, 1), 0m, 10m), "you")));

        await AddBalanceOwingAsync("current", new DateOnly(2026, 3, 10), 500m, owed: 900m);

        if (justMe)
        {
            await ChooseJustMeAsync();
        }

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points[^1].NetWorth).IsEqualTo((decimal)expected);
            await Assert.That(history.Breakdown.Select(static x => x.Name)).IsEquivalentTo(names);
            await Assert.That(history.Breakdown.Sum(static x => x.Amount)).IsEqualTo((decimal)expected);
        }
    }

    [Test]
    public async Task GetNetWorthAsync_CountsEachAssetFromItsFirstValue_AndEachNewValueOnItsDay()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 1), 1000m, false),
            (new DateOnly(2026, 3, 10), 1200m, false));

        await AddAssetAsync(Username, "Home", (new DateOnly(2026, 3, 5), 50_000m),
            (new DateOnly(2026, 3, 12), 51_000m));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points.Select(static x => (x.Date, x.Assets, x.NetWorth))).IsEquivalentTo(
                [
                    (new DateOnly(2026, 3, 1), 1000m, 1000m), (new DateOnly(2026, 3, 5), 51_000m, 51_000m),
                    (new DateOnly(2026, 3, 10), 51_200m, 51_200m), (new DateOnly(2026, 3, 12), 52_200m, 52_200m)
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(history.ChangeThisMonth).IsNull();

            await Assert.That(history.Breakdown.Select(static x => (x.Name, x.Kind, x.Amount))).Contains(
                ("Home", NetWorthItemKind.Asset, 51_000m));
        }
    }

    [Test]
    public async Task GetNetWorthAsync_AssetsWithoutABank_AreItsNetWorth()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        await AddAssetAsync(Username, "Pension", (new DateOnly(2026, 3, 1), 40_000m));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points.Single().NetWorth).IsEqualTo(40_000m);
            await Assert.That(history.Breakdown.Single().Kind).IsEqualTo(NetWorthItemKind.Asset);
        }
    }

    [Test]
    public async Task GetNetWorthAsync_LeavesOutOtherUsersAssets()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername));
        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 500m, false));
        await AddAssetAsync(OtherUsername, "Home", (new DateOnly(2026, 3, 5), 50_000m));

        // Act
        NetWorthHistory history = await BuildSubject(Username).GetNetWorthAsync(null, CancellationToken);

        // Assert
        await Assert.That(history.Points.Select(static x => x.NetWorth)).IsEquivalentTo([500m]);
    }

    [Test]
    public async Task GetBalanceHistoriesAsync_ListsEachAccountsBalancesFromTheDay()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 1), 10m, true),
            (new DateOnly(2026, 3, 9), 90m, false), (new DateOnly(2026, 3, 10), 100m, false));

        // Act
        List<AccountBalanceHistory> histories = await BuildSubject(Username)
            .GetBalanceHistoriesAsync(new DateOnly(2026, 3, 9), CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        AccountBalanceHistory current = histories.Single();

        using (Assert.Multiple())
        {
            await Assert.That(current.AccountId).IsEqualTo(Scenario.AccountMappings["current"]);

            await Assert.That(current.Points.Select(static x => x.Amount)).IsEquivalentTo([90m, 100m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetBalanceHistoriesAsync_LeavesOutOtherUsersAccounts()
    {
        // Arrange
        await SeedAccountsAsync(OtherUsername);
        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 100m, false));
        await Scenario.Do(s => s.UserScenario.WithUser(Username));

        // Act
        List<AccountBalanceHistory> histories = await BuildSubject(Username)
            .GetBalanceHistoriesAsync(null, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(histories).IsEmpty();
    }

    [Test]
    public async Task GetProjectionAsync_NotSaidWhenBorn_AsksForItWithEveryKindFollowingInflation()
    {
        // Arrange
        await SeedAccountsAsync(Username);

        // Act
        NetWorthProjection projection =
            await BuildSubject(Username).GetProjectionAsync(ProjectionWhatIf.None, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(projection.NeedsBornIn).IsTrue();
            await Assert.That(projection.Points).IsEmpty();
            await Assert.That(projection.TargetAge).IsEqualTo(67);
            await Assert.That(projection.Settings.GrowthRates).Count().IsEqualTo(6);
            await Assert.That(projection.Settings.GrowthRates.All(static x => x.Rate is null)).IsTrue();
        }
    }

    [Test]
    public async Task SaveProjectionSettingsAsync_CarriesTodaysNetWorthToTheTargetAge()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 1000m, false));

        // Act
        NetWorthProjection projection = await BuildSubject(Username).SaveProjectionSettingsAsync(
            Settings(monthlySaving: 100m), CancellationToken);

        // Assert, 51 months to June 2030 at 100 a month, nothing growing past inflation
        using (Assert.Multiple())
        {
            await Assert.That(projection.Points.Select(static x => x.Age)).IsEquivalentTo([35, 36, 37, 38, 39, 40],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(projection.Points[0].Middle).IsEqualTo(1000m);
            await Assert.That(projection.Points[^1].Middle).IsEqualTo(6100m);
            await Assert.That(projection.Points[^1].On).IsEqualTo(new DateOnly(2030, 6, 1));
            await Assert.That(projection.Settings.BornIn).IsEqualTo(new DateOnly(1990, 6, 1));
        }
    }

    [Test]
    public async Task GetProjectionAsync_WhatIf_AddsTheSavingAndTheYears()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 1000m, false));
        NetWorthService subject = BuildSubject(Username);
        await subject.SaveProjectionSettingsAsync(Settings(monthlySaving: 100m), CancellationToken);

        // Act
        NetWorthProjection projection = await subject.GetProjectionAsync(
            new ProjectionWhatIf { ExtraMonthlySaving = 50m, YearsLater = 2 }, CancellationToken);

        // Assert, 75 months at 150 a month
        using (Assert.Multiple())
        {
            await Assert.That(projection.TargetAge).IsEqualTo(42);
            await Assert.That(projection.MonthlySaving).IsEqualTo(150m);
            await Assert.That(projection.Points[^1].Middle).IsEqualTo(1000m + 75 * 150m);
            await Assert.That(projection.Settings.TargetAge).IsEqualTo(40);
        }
    }

    [Test]
    public async Task GetProjectionAsync_NoSavingGiven_WorksItOutAddingBackPaymentsIntoAssets()
    {
        // Arrange
        await SeedAccountsAsync(Username)
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current",
                Spent(2000m, new DateTime(2026, 1, 28, 9, 0, 0, DateTimeKind.Utc))))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "current",
                Spent(-500m, new DateTime(2026, 2, 3, 9, 0, 0, DateTimeKind.Utc))))
            .Do(s => s.TransactionScenario.WithTransaction("pension", "current",
                Spent(-300m, new DateTime(2026, 2, 10, 9, 0, 0, DateTimeKind.Utc))))
            .Do(s => s.TransactionScenario.WithTransaction("this month", "current",
                Spent(-900m, new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc))));

        await PayIntoNewPensionAsync("pension");
        NetWorthService subject = BuildSubject(Username);
        await subject.SaveProjectionSettingsAsync(Settings(monthlySaving: null), CancellationToken);

        // Act
        NetWorthProjection projection = await subject.GetProjectionAsync(ProjectionWhatIf.None, CancellationToken);

        // Assert, 1,500 over January and February, the pension payment still the user's and this month left out
        using (Assert.Multiple())
        {
            await Assert.That(projection.WorkedOutSaving).IsEqualTo(750m);
            await Assert.That(projection.WorkedOutMonths).IsEqualTo(2);
            await Assert.That(projection.MonthlySaving).IsEqualTo(750m);
        }
    }

    [Test]
    public async Task GetProjectionAsync_ADebt_IsPaidOffAtItsMonthlyPayment()
    {
        // Arrange
        await SeedAccountsAsync(Username)
            .Do(s => s.DebtScenario.WithDebt("loan", Username, userId =>
                new Debt(userId, "Car loan", null, 900m, new DateOnly(2026, 1, 1), 0m, 100m)));

        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 1000m, false));
        NetWorthService subject = BuildSubject(Username);

        // Act
        NetWorthProjection projection =
            await subject.SaveProjectionSettingsAsync(Settings(monthlySaving: 0m), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(projection.Payoffs.Select(static x => x.Name)).IsEquivalentTo(["Car loan"]);
            await Assert.That(projection.Payoffs[0].On).IsEqualTo(new DateOnly(2026, 12, 1));
            await Assert.That(projection.Points[0].Middle).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task GetProjectionAsync_AHome_GivesTheFigureWithoutIt()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        await AddBalancesAsync("current", (new DateOnly(2026, 3, 10), 1000m, false));
        await AddAssetAsync(Username, "Home", (new DateOnly(2026, 1, 1), 250_000m));

        // Act
        NetWorthProjection projection =
            await BuildSubject(Username).SaveProjectionSettingsAsync(Settings(monthlySaving: 0m), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(projection.HasHome).IsTrue();
            await Assert.That(projection.Points[0].Middle).IsEqualTo(251_000m);
            await Assert.That(projection.Points[0].WithoutHome).IsEqualTo(1000m);
        }
    }

    [Test]
    public async Task SaveProjectionSettingsAsync_BornAfterToday_Throws()
    {
        // Arrange
        await SeedAccountsAsync(Username);
        ProjectionSettings settings = Settings(monthlySaving: 0m);
        settings.BornIn = new DateOnly(2026, 4, 1);

        // Act & Assert
        await Assert.That(() => BuildSubject(Username).SaveProjectionSettingsAsync(settings, CancellationToken))
            .Throws<DomainRuleException>();
    }

    /// <summary>
    /// Born June 1990, running to 40 with no inflation and nothing growing.
    /// </summary>
    private static ProjectionSettings Settings(decimal? monthlySaving) => new()
    {
        BornIn = new DateOnly(1990, 6, 17),
        TargetAge = 40,
        Inflation = 0,
        MonthlySaving = monthlySaving
    };

    /// <summary>
    /// Money in or out, counted as income or spending.
    /// </summary>
    private static TransactionDetails Spent(decimal amount, DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            Currency = "GBP",
            OccurredAt = occurredAt,
            LabelledAsTransfer = false
        };

    /// <summary>
    /// Links the transaction to a new pension as money paid into it.
    /// </summary>
    private async Task PayIntoNewPensionAsync(string transactionName)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid userId = Scenario.UserMappings[Username];
        Asset pension = new(userId, "Pension", AssetKind.Pension, 10_000m, new DateOnly(2026, 1, 1), null);
        context.Assets.Add(pension);
        Guid transactionId = Scenario.TransactionMappings[transactionName];
        BankTransaction transaction = context.BankTransactions.Single(x => x.Id == transactionId);
        transaction.PayIntoAsset(pension, userId, Now);

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// Each day's closing balance for the account, and the day's net worth from it alone.
    /// </summary>
    private async Task AddBalancesAsync(string accountName,
        params (DateOnly Day, decimal Current, bool Derived)[] days)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid accountId = Scenario.AccountMappings[accountName];
        BankAccount account = context.BankAccounts.Single(x => x.Id == accountId);

        foreach ((DateOnly day, decimal current, bool derived) in days)
        {
            BalanceSnapshotSource source = derived ? BalanceSnapshotSource.Derived : BalanceSnapshotSource.Synced;

            BalanceSnapshot balance = new(account.UserId, accountId, day,
                new AccountBalance(current, current, day.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)), source,
                isStale: false);

            context.BalanceSnapshots.Add(balance);

            if (context.NetWorthSnapshots.Local.All(x => x.Date != day) &&
                !context.NetWorthSnapshots.Any(x => x.UserId == account.UserId && x.Date == day))
            {
                context.NetWorthSnapshots.Add(new DomainNetWorthSnapshot(account.UserId, day, [balance]));
            }
        }

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// The account's closing balance on the day, and the day's net worth from it less what the user's debts owed.
    /// </summary>
    private async Task AddBalanceOwingAsync(string accountName, DateOnly day, decimal current, decimal owed)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid accountId = Scenario.AccountMappings[accountName];
        BankAccount account = context.BankAccounts.Single(x => x.Id == accountId);

        BalanceSnapshot balance = new(account.UserId, accountId, day,
            new AccountBalance(current, current, day.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)),
            BalanceSnapshotSource.Synced, isStale: false);

        context.BalanceSnapshots.Add(balance);
        context.NetWorthSnapshots.Add(new DomainNetWorthSnapshot(account.UserId, day, [balance], owed));

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// The debt, belonging to the household member.
    /// </summary>
    private Debt OwnedBy(Debt debt, string householdMemberName)
    {
        debt.BelongTo(Scenario.HouseholdMemberMappings[householdMemberName]);

        return debt;
    }

    /// <summary>
    /// The user chooses Just me.
    /// </summary>
    private async Task ChooseJustMeAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SharingSettings settings = new(Scenario.UserMappings[Username]);
        settings.ShowShared(false);
        context.SharingSettings.Add(settings);

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>
    /// An asset with its values, the first being when it was added.
    /// </summary>
    private async Task AddAssetAsync(string username, string name, params (DateOnly On, decimal Value)[] values)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Asset asset = new(Scenario.UserMappings[username], name, AssetKind.Property, values[0].Value, values[0].On,
            remindEveryMonths: null);

        foreach ((DateOnly on, decimal value) in values.Skip(1))
        {
            asset.SetValue(on, value);
        }

        context.Assets.Add(asset);
        await context.SaveChangesAsync(CancellationToken);
    }

    private Task<TestingScenario> SeedAccountsAsync(string username) =>
        Scenario.Do(s => s.UserScenario.WithUser(username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-card", "CREDIT_CARD", "Card", "GBP",
                    BankAccountKind.Card)));

    private NetWorthService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<NetWorthService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));
}
