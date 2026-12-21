using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Transactions;
using BillSource = FinanceTracker.Domain.Bills.BillSource;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Asset = FinanceTracker.Contracts.Assets.Asset;
using AssetLinkKind = FinanceTracker.Contracts.Assets.AssetLinkKind;
using Bill = FinanceTracker.Contracts.Bills.Bill;
using DomainBill = FinanceTracker.Domain.Bills.Bill;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Assets;

/// <summary>
/// A car valued at £8,000 on 1 January 2025, and transactions on the user's current account. Today is 2 November 2026,
/// so the last 12 full months run from 1 November 2025 to 31 October 2026.
/// </summary>
public class AssetRunningCostsTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private Guid _carId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("fuel", "main", Paid(-60m, 2026, 9, 1, "Transport")))
            .Do(s => s.TransactionScenario.WithTransaction("repair", "main", Paid(-400m, 2026, 3, 10)))
            .Do(s => s.TransactionScenario.WithTransaction("refund", "main", Paid(50m, 2026, 3, 20)))
            .Do(s => s.TransactionScenario.WithTransaction("old", "main", Paid(-300m, 2025, 6, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("today", "main", Paid(-20m, 2026, 11, 1)))
            .Do(s => s.TransactionScenario.WithTransaction("insurance", "main", Paid(-35m, 2026, 10, 5)))
            .Do(s => s.TransactionScenario.WithTransaction("deposit", "main", Paid(-1_000m, 2026, 5, 1)));

        Asset car = await Subject().AddAssetAsync(new NewAsset
        {
            Name = "Car",
            Kind = AssetKind.Vehicle,
            Value = 8_000m,
            ValuedOn = new DateOnly(2025, 1, 1),
            RemindEveryMonths = null
        }, CancellationToken);
        _carId = car.Id;
    }

    [Test]
    public async Task GetAssetAsync_ACost_CountsInRunningCosts_NotItsValue()
    {
        // Arrange
        await LinkAsync("fuel", AssetLinkKind.Cost);

        // Act
        Asset car = await Subject().GetAssetAsync(_carId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(car.Value).IsEqualTo(8_000m);
            await Assert.That(car.Payments).IsEmpty();
            await Assert.That(car.RunningCosts.Total).IsEqualTo(60m);
            await Assert.That(car.RunningCosts.MonthlyAverage).IsEqualTo(5m);
            await Assert.That(car.RunningCosts.Payments.Select(static x => x.Amount)).IsEquivalentTo([60m]);
        }
    }

    [Test]
    public async Task GetAssetAsync_LastTwelveFullMonths_ByMonthAndTag_MoneyBackTakesOff()
    {
        // Arrange
        await LinkAsync("fuel", AssetLinkKind.Cost);
        await LinkAsync("repair", AssetLinkKind.Cost);
        await LinkAsync("refund", AssetLinkKind.Cost);
        await LinkAsync("old", AssetLinkKind.Cost);
        await LinkAsync("today", AssetLinkKind.Cost);

        // Act
        AssetRunningCosts costs = (await Subject().GetAssetAsync(_carId, CancellationToken)).RunningCosts;

        // Assert
        AssetCostMonth march = costs.Months.Single(static x => x.Month == new DateOnly(2026, 3, 1));
        AssetCostMonth september = costs.Months.Single(static x => x.Month == new DateOnly(2026, 9, 1));
        using (Assert.Multiple())
        {
            await Assert.That(costs.From).IsEqualTo(new DateOnly(2025, 11, 1));
            await Assert.That(costs.To).IsEqualTo(new DateOnly(2026, 10, 31));
            await Assert.That(costs.Months).Count().IsEqualTo(12);
            await Assert.That(costs.Total).IsEqualTo(410m);
            await Assert.That(march.Total).IsEqualTo(350m);
            await Assert.That(march.Tags.Select(static x => (x.Tag, x.Amount)))
                .IsEquivalentTo([(AssetCosts.Untagged, 350m)]);
            await Assert.That(september.Tags.Select(static x => (x.Tag, x.Amount)))
                .IsEquivalentTo([("Transport", 60m)]);
        }
    }

    [Test]
    public async Task GetAssetAsync_UsersTag_WinsOverTheBanksCategory()
    {
        // Arrange
        await Scenario.Do(s => s.ClassificationScenario.WithClassification("fuel-tag", Username, "Fuel"))
            .Do(s => s.TransactionScenario.WithCustomClassification("fuel", "fuel-tag"));
        await LinkAsync("fuel", AssetLinkKind.Cost);

        // Act
        AssetRunningCosts costs = (await Subject().GetAssetAsync(_carId, CancellationToken)).RunningCosts;

        // Assert
        AssetCostMonth september = costs.Months.Single(static x => x.Month == new DateOnly(2026, 9, 1));
        await Assert.That(september.Tags.Select(static x => (x.Tag, x.Amount))).IsEquivalentTo([("Fuel", 60m)]);
    }

    [Test]
    public async Task GetAssetAsync_SinceTotal_CountsFromWhenTheyGotIt()
    {
        // Arrange
        await LinkAsync("old", AssetLinkKind.Cost);
        await LinkAsync("fuel", AssetLinkKind.Cost);
        await LinkAsync("today", AssetLinkKind.Cost);
        Asset saved = await Subject().GetAssetAsync(_carId, CancellationToken);
        await Subject().UpdateAssetAsync(_carId, Save(saved, new DateOnly(2025, 5, 1)), CancellationToken);

        // Act
        Asset car = await Subject().GetAssetAsync(_carId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(car.OwnedSince).IsEqualTo(new DateOnly(2025, 5, 1));
            await Assert.That(car.RunningCosts.Since).IsEqualTo(new DateOnly(2025, 5, 1));
            await Assert.That(car.RunningCosts.SinceTotal).IsEqualTo(380m);
        }
    }

    [Test]
    public async Task GetAssetAsync_NotSaidWhenTheyGotIt_CountsFromWhenItWasAdded()
    {
        // Arrange
        await LinkAsync("old", AssetLinkKind.Cost);
        await LinkAsync("today", AssetLinkKind.Cost);

        // Act
        AssetRunningCosts costs = (await Subject().GetAssetAsync(_carId, CancellationToken)).RunningCosts;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(costs.Since).IsLessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow));
            await Assert.That(costs.SinceTotal).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task UpdateAssetAsync_GotItAfterToday_IsRefused()
    {
        // Arrange
        Asset saved = await Subject().GetAssetAsync(_carId, CancellationToken);

        // Act & Assert
        await Assert.That(() => Subject().UpdateAssetAsync(_carId, Save(saved, new DateOnly(2026, 11, 3)),
            CancellationToken)).Throws<DomainRuleException>();
    }

    [Test]
    public async Task GetAssetAsync_ValueChange_OverTheSameMonths()
    {
        // Arrange
        await Subject().SetValueAsync(_carId, new SetAssetValue { On = new DateOnly(2026, 6, 1), Value = 7_000m },
            CancellationToken);
        await LinkAsync("deposit", AssetLinkKind.Value);

        // Act
        Asset car = await Subject().GetAssetAsync(_carId, CancellationToken);

        // Assert
        await Assert.That(car.RunningCosts.ValueChange).IsEqualTo(-1_000m);
    }

    [Test]
    public async Task GetAssetAsync_ValueChange_NoValueAtTheStart_IsNull()
    {
        // Arrange
        Asset added = await Subject().AddAssetAsync(new NewAsset
        {
            Name = "Van",
            Kind = AssetKind.Vehicle,
            Value = 5_000m,
            ValuedOn = new DateOnly(2026, 4, 1),
            RemindEveryMonths = null
        }, CancellationToken);

        // Act
        Asset van = await Subject().GetAssetAsync(added.Id, CancellationToken);

        // Assert
        await Assert.That(van.RunningCosts.ValueChange).IsNull();
    }

    [Test]
    public async Task GetAssetAsync_ABillsPayments_CountAsCosts_UnlessLinkedThemselves()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("insure", Username, "main", Insurance))
            .Do(s => s.TransactionScenario.WithBillPayment("insurance", "insure"))
            .Do(s => s.TransactionScenario.WithBillPayment("fuel", "insure"));
        await LinkAsync("fuel", AssetLinkKind.Value);
        await SaveBillAsync(_carId);

        // Act
        Asset car = await Subject().GetAssetAsync(_carId, CancellationToken);

        // Assert
        AssetCostItem payment = car.RunningCosts.Payments.Single();
        using (Assert.Multiple())
        {
            await Assert.That(car.RunningCosts.Total).IsEqualTo(35m);
            await Assert.That(payment.Amount).IsEqualTo(35m);
            await Assert.That(payment.BillName).IsEqualTo("Insurance");
            await Assert.That(payment.TransactionId).IsEqualTo(Scenario.TransactionMappings["insurance"]);
        }
    }

    [Test]
    public async Task UpdateBillAsync_AnAsset_IsNamedOnTheBill()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("insure", Username, "main", Insurance));

        // Act
        Bill bill = await SaveBillAsync(_carId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.AssetId).IsEqualTo(_carId);
            await Assert.That(bill.AssetName).IsEqualTo("Car");
        }
    }

    [Test]
    public async Task UpdateBillAsync_AnAssetThatIsntTheirs_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("insure", Username, "main", Insurance));

        // Act & Assert
        await Assert.That(() => SaveBillAsync(Guid.NewGuid())).Throws<NotFoundException>();
    }

    [Test]
    public async Task DeleteAssetAsync_UnlinksItsBills()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("insure", Username, "main", Insurance));
        await SaveBillAsync(_carId);

        // Act
        await Subject().DeleteAssetAsync(_carId, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DomainBill bill = await context.Bills.SingleAsync(CancellationToken);
        await Assert.That(bill.AssetId).IsNull();
    }

    [Test]
    public async Task PayIntoAssetAsync_AsACost_SaysSoOnTheTransaction()
    {
        // Act
        Transaction linked = await LinkAsync("fuel", AssetLinkKind.Cost);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(linked.Asset!.AssetName).IsEqualTo("Car");
            await Assert.That(linked.Asset.Kind).IsEqualTo(AssetLinkKind.Cost);
        }
    }

    private Task<Transaction> LinkAsync(string transaction, AssetLinkKind kind) =>
        Subject().PayIntoAssetAsync(Scenario.TransactionMappings[transaction],
            new PayIntoAsset { AssetId = _carId, Kind = kind }, CancellationToken);

    private async Task<Bill> SaveBillAsync(Guid assetId)
    {
        Guid billId = Scenario.BillMappings["insure"];
        Bill bill = await BillsSubject().GetBillAsync(billId, CancellationToken);
        return await BillsSubject().UpdateBillAsync(billId, new SaveBill
        {
            AccountId = bill.AccountId,
            Name = bill.Name,
            Payee = bill.Payee,
            Frequency = bill.Frequency,
            ExpectedAmount = bill.ExpectedAmount,
            NextDue = bill.NextDue!.Value,
            TolerancePercent = bill.TolerancePercent,
            AssetId = assetId
        }, CancellationToken);
    }

    private static DomainBill Insurance(Guid userId, Guid accountId) =>
        new(userId, accountId, "Insurance", "INSURE CO", Domain.Bills.BillFrequency.Monthly, 35m,
            new DateOnly(2026, 1, 5), BillSource.Manual);

    private static SaveAsset Save(Asset asset, DateOnly? ownedSince) => new()
    {
        Name = asset.Name,
        Kind = asset.Kind,
        RemindEveryMonths = asset.RemindEveryMonths,
        IsIsa = asset.IsIsa,
        BelongsToHouseholdMemberId = asset.BelongsToHouseholdMemberId,
        OwnedSince = ownedSince
    };

    private static TransactionDetails Paid(decimal amount, int year, int month, int day, params string[] tags) =>
        new(Guid.NewGuid().ToString(), "CAR CO", TransactionType.Debit, "PURCHASE", amount, "GBP",
            new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Utc), false, [.. tags], TransactionMetadata.None,
            false);

    private AssetsService Subject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)));

    private BillsService BillsSubject()
    {
        FixedTimeProvider time = new(Now);
        return new BillsService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillsService>.Instance,
            new BillSyncService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillSyncService>.Instance,
                time, TestMetrics.Unobserved), time, new AccountScope(CurrentUserFor(Username)));
    }
}
