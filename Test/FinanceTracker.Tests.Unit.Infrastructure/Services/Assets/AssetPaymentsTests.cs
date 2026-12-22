using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Asset = FinanceTracker.Contracts.Assets.Asset;
using DomainRule = FinanceTracker.Domain.Rules.Rule;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Assets;

/// <summary>
/// A pension valued at £40,000 on 2 August, and transactions on the user's current account. £500 paid in on 1 July,
/// before it was valued, £900 paid in on 1 September and £250 taken out on 1 October.
/// </summary>
public class AssetPaymentsTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private Guid _pensionId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("july", "main", Paid(-500m, 7, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("september", "main", Paid(-900m, 9, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("october", "main", Paid(250m, 10, 1)));

        Asset pension = await Subject().AddAssetAsync(new NewAsset
        {
            Name = "Pension",
            Kind = AssetKind.Pension,
            Value = 40_000m,
            ValuedOn = new DateOnly(2026, 8, 2),
            RemindEveryMonths = null
        }, CancellationToken);

        _pensionId = pension.Id;
    }

    [Test]
    public async Task PayIntoAssetAsync_SaysWhichAssetOnTheTransaction()
    {
        // Act
        Transaction linked = await LinkAsync("september");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(linked.Asset!.AssetName).IsEqualTo("Pension");
            await Assert.That(linked.Asset.DecidedBy).IsEqualTo(TransferDecidedBy.User);
            await Assert.That(linked.Asset.OwnerName).IsNull();
        }
    }

    [Test]
    public async Task GetAssetAsync_MoneyOutAdds_MoneyInTakesOff_BeforeItsFirstValueLeftOut()
    {
        // Arrange
        await LinkAsync("july");
        await LinkAsync("september");
        await LinkAsync("october");

        // Act
        Asset pension = await Subject().GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pension.Value).IsEqualTo(40_650m);
            await Assert.That(pension.ValuedOn).IsEqualTo(new DateOnly(2026, 8, 2));

            await Assert.That(pension.History.Select(static x => (x.On, x.Value))).IsEquivalentTo(
                [
                    (new DateOnly(2026, 8, 2), 40_000m), (new DateOnly(2026, 9, 1), 40_900m),
                    (new DateOnly(2026, 10, 1), 40_650m)
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(pension.Payments.Select(static x => x.Amount)).IsEquivalentTo([-250m, 900m, 500m],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task SetValueAsync_ALaterValue_ReplacesThePaymentsBeforeIt()
    {
        // Arrange
        await LinkAsync("september");
        await LinkAsync("october");

        // Act
        Asset pension = await Subject().SetValueAsync(_pensionId,
            new SetAssetValue { On = new DateOnly(2026, 10, 15), Value = 42_000m }, CancellationToken);

        // Assert
        await Assert.That(pension.Value).IsEqualTo(42_000m);
    }

    [Test]
    public async Task PayIntoAssetAsync_None_TakesItOff()
    {
        // Arrange
        await LinkAsync("september");

        // Act
        Transaction unlinked = await Subject().PayIntoAssetAsync(Scenario.TransactionMappings["september"],
            new PayIntoAsset { AssetId = null }, CancellationToken);

        Asset pension = await Subject().GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(unlinked.Asset!.AssetId).IsNull();
            await Assert.That(pension.Value).IsEqualTo(40_000m);
        }
    }

    [Test]
    public async Task PayIntoAssetAsync_AnAssetThatIsntTheirs_IsNotFound() =>
        await Assert.That(() => Subject().PayIntoAssetAsync(Scenario.TransactionMappings["september"],
                new PayIntoAsset { AssetId = Guid.NewGuid() }, CancellationToken))
            .Throws<NotFoundException>();

    [Test]
    public async Task NetWorth_CountsWhatWasPaidIn_OnItsDay()
    {
        // Arrange
        await LinkAsync("september");

        // Act
        NetWorthHistory history = await new NetWorthService(CurrentUserFor(Username), DbContextFactory,
                NullLogger<NetWorthService>.Instance, new FixedTimeProvider(Now),
                new AccountScope(CurrentUserFor(Username)))
            .GetNetWorthAsync(null, CancellationToken);

        // Assert
        await Assert.That(history.Points.Select(static x => (x.Date, x.NetWorth))).IsEquivalentTo(
            [(new DateOnly(2026, 8, 2), 40_000m), (new DateOnly(2026, 9, 1), 40_900m)],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task DeleteAssetAsync_TakesItOffItsTransactionsAndRules()
    {
        // Arrange
        await LinkAsync("september");
        Guid ruleId;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Domain.Assets.Asset asset = await context.Assets.SingleAsync(CancellationToken);

            DomainRule rule = new(Scenario.UserMappings[Username], "Pension", 0, RuleMatchMode.All,
                [new RuleCondition(RuleField.Description, RuleOperator.Contains, "PENSION")],
                [RuleAction.PayIntoAsset(asset)]);

            context.Rules.Add(rule);
            await context.SaveChangesAsync(CancellationToken);
            ruleId = rule.Id;
        }

        // Act
        await Subject().DeleteAssetAsync(_pensionId, CancellationToken);

        // Assert
        await using FinanceTrackerContext after = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction transaction = await after.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings["september"], CancellationToken);

        DomainRule saved = await after.Rules.SingleAsync(x => x.Id == ruleId, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(transaction.AssetPayment).IsNull();
            await Assert.That(saved.Actions).IsEmpty();
            await Assert.That(saved.IsEnabled).IsFalse();
        }
    }

    [Test]
    public async Task LinkedBeforeCostsCame_ReadsBackAsChangingItsValue()
    {
        // Arrange, a link from before it had a kind, then the update the AssetRunningCosts migration makes
        await LinkAsync("september");

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            await context.Database.ExecuteSqlRawAsync("""
                UPDATE "BankTransactions" SET "AssetPayment_Kind" = NULL
                """, CancellationToken);

            await context.Database.ExecuteSqlRawAsync("""
                UPDATE "BankTransactions"
                SET "AssetPayment_Kind" = 'Value', "IntegrityTag" = NULL
                WHERE "AssetPayment_Source" IS NOT NULL
                """, CancellationToken);
        }

        // Act
        await new FinanceTrackerContextKeyRotator(DbContextFactory,
                NullLogger<FinanceTrackerContextKeyRotator>.Instance)
            .RotateAsync(CancellationToken);

        Asset pension = await Subject().GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pension.Value).IsEqualTo(40_900m);
            await Assert.That(pension.RunningCosts.Payments).IsEmpty();
        }
    }

    private Task<Transaction> LinkAsync(string transaction) =>
        Subject().PayIntoAssetAsync(Scenario.TransactionMappings[transaction],
            new PayIntoAsset { AssetId = _pensionId }, CancellationToken);

    private static TransactionDetails Paid(decimal amount, int month, int day) =>
        new(Guid.NewGuid().ToString(), "PENSION CO", TransactionType.Debit, "PURCHASE", amount, "GBP",
            new DateTime(2026, month, day, 12, 0, 0, DateTimeKind.Utc), false, [], TransactionMetadata.None, false);

    private AssetsService Subject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)));
}
