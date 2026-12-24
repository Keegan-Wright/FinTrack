using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

/// <summary>
/// A payday allocation sharing out 1,000, with 200 a month going off FinTrack into a pension worth 40,000.
/// </summary>
public class PaydayAssetTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid PensionLineId = Guid.NewGuid();

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();
    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();
    private readonly IBillsService _billsService = Substitute.For<IBillsService>();
    private readonly IYearlyCostsService _yearlyCostsService = Substitute.For<IYearlyCostsService>();

    private Guid _pensionId;

    public PaydayAssetTests()
    {
        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Budget>());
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

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

        Asset pension = await Assets(Username).AddAssetAsync(Pension(), CancellationToken);
        _pensionId = pension.Id;
    }

    [Test]
    public async Task GetChoicesAsync_OffersTheAssetsTheyCanChange()
    {
        // Act
        PaydayAllocationChoices choices = await Allocation().GetChoicesAsync(CancellationToken);

        // Assert
        await Assert.That(choices.Assets.Single().Name).IsEqualTo("Pension");
    }

    [Test]
    public async Task SaveAllocationAsync_ALineIntoTheirPension_KeepsIt()
    {
        // Act
        YourPaydayAllocation allocation = await SaveAsync(_pensionId);

        // Assert
        await Assert.That(allocation.Lines[0].TargetId).IsEqualTo(_pensionId);
    }

    [Test]
    public async Task SaveAllocationAsync_IntoAnAssetTheyDontSee_IsNotFound()
    {
        // Arrange
        Asset theirs = await Assets(OtherUsername).AddAssetAsync(Pension(), CancellationToken);

        // Act, Assert
        await Assert.That(() => SaveAsync(theirs.Id)).Throws<NotFoundException>();
    }

    [Test]
    public async Task TickLineAsync_LineIntoThePension_AddsToItsValue_AndIsListed()
    {
        // Arrange
        await SaveAsync(_pensionId);

        // Act
        await Allocation().TickLineAsync(PensionLineId, new TickPaydayLine { IsDone = true }, CancellationToken);
        Asset pension = await Assets(Username).GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pension.Value).IsEqualTo(40_200m);
            await Assert.That(pension.PaydayPayments.Single().Name).IsEqualTo("Pension top-up");
            await Assert.That(pension.PaydayPayments.Single().Amount).IsEqualTo(200m);
            await Assert.That(pension.PaydayPayments.Single().On).IsEqualTo(new DateOnly(2026, 11, 4));
        }
    }

    [Test]
    public async Task GetAssetAsync_LineNotTicked_LeavesItsValue()
    {
        // Arrange
        await SaveAsync(_pensionId);

        // Act
        Asset pension = await Assets(Username).GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pension.Value).IsEqualTo(40_000m);
            await Assert.That(pension.PaydayPayments).IsEmpty();
        }
    }

    [Test]
    public async Task TickLineAsync_ThenUnticked_TakesItBackOff()
    {
        // Arrange
        await SaveAsync(_pensionId);
        await Allocation().TickLineAsync(PensionLineId, new TickPaydayLine { IsDone = true }, CancellationToken);

        // Act
        await Allocation().TickLineAsync(PensionLineId, new TickPaydayLine { IsDone = false }, CancellationToken);
        Asset pension = await Assets(Username).GetAssetAsync(_pensionId, CancellationToken);

        // Assert
        await Assert.That(pension.Value).IsEqualTo(40_000m);
    }

    [Test]
    public async Task DeleteAssetAsync_TakesItOffTheLine_WhichStillGoesElsewhere()
    {
        // Arrange
        await SaveAsync(_pensionId);

        // Act
        await Assets(Username).DeleteAssetAsync(_pensionId, CancellationToken);
        YourPaydayAllocation allocation = await Allocation().GetAllocationAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(allocation.Lines[0].TargetId).IsNull();
            await Assert.That(allocation.Lines[0].Name).IsEqualTo("Pension top-up");
        }
    }

    private Task<YourPaydayAllocation> SaveAsync(Guid assetId) =>
        Allocation().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 1_000m,
            Lines =
            [
                new PaydayAllocationLine
                {
                    Id = PensionLineId, Kind = AllocationLineKind.Elsewhere, Name = "Pension top-up",
                    TargetId = assetId, Destination = AllocationDestination.OffFinTrack,
                    Amount = AllocationAmount.Fixed, Value = 200m
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

    private static NewAsset Pension() => new()
    {
        Name = "Pension",
        Kind = AssetKind.Pension,
        Value = 40_000m,
        ValuedOn = new DateOnly(2026, 1, 1),
        RemindEveryMonths = null
    };

    private AssetsService Assets(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));

    private PaydayAllocationService Allocation() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), _budgetsService,
            _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);
}
