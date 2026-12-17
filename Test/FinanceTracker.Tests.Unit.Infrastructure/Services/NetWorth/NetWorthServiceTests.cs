using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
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
        await AddAssetAsync(Username, "Home", (new DateOnly(2026, 3, 5), 50_000m), (new DateOnly(2026, 3, 12), 51_000m));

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
