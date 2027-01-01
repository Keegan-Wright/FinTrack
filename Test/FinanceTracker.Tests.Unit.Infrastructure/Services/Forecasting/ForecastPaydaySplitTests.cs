using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Infrastructure.Forecasting;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Forecasting;

public class ForecastPaydaySplitTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DateOnly[] Paydays = [new(2026, 12, 31), new(2027, 1, 29)];
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid SaverId = Guid.NewGuid();

    [Test]
    public async Task Items_LineMovedToAnAccountWaiting_LandsTodayAndEachPayday()
    {
        // Arrange
        YourPaydayAllocation allocation = Allocation(Line("Holiday", AllocationDestination.Account, 200m,
            AllocationLineProgress.Waiting));

        // Act
        List<ForecastItem> items = [.. ForecastPaydaySplit.Items(allocation, Paydays, Today)];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Select(static x => x.On)).IsEquivalentTo([Today, .. Paydays]);
            await Assert.That(items.All(static x => x.Amount == -200m && x.MovedTo == SaverId)).IsTrue();
            await Assert.That(items.All(static x => x.AccountId == AccountId)).IsTrue();
            await Assert.That(items.All(static x => x.Name == "Holiday")).IsTrue();
        }
    }

    [Test]
    public async Task Items_LineAlreadyMoved_OnlyLandsOnPaydaysAhead()
    {
        // Arrange
        YourPaydayAllocation allocation = Allocation(Line("Holiday", AllocationDestination.Account, 200m,
            AllocationLineProgress.Seen));

        // Act
        List<ForecastItem> items = [.. ForecastPaydaySplit.Items(allocation, Paydays, Today)];

        // Assert
        await Assert.That(items.Select(static x => x.On)).IsEquivalentTo(Paydays);
    }

    [Test]
    public async Task Items_LineOffFinTrack_LeavesTheirAccounts()
    {
        // Arrange
        YourPaydayAllocation allocation = Allocation(Line("Pension", AllocationDestination.OffFinTrack, 100m,
            AllocationLineProgress.Seen));

        // Act
        ForecastItem item = ForecastPaydaySplit.Items(allocation, Paydays, Today).First();

        // Assert
        await Assert.That(item.MovedTo).IsNull();
    }

    [Test]
    public async Task Items_LineStayingInTheAccountOrGivenNothing_IsLeftOut()
    {
        // Arrange
        YourPaydayAllocation allocation = Allocation(
            Line("Food", AllocationDestination.StaysInAccount, 300m, AllocationLineProgress.NothingToMove),
            Line("Holiday", AllocationDestination.Account, 0m, AllocationLineProgress.NothingToMove));

        // Act
        IEnumerable<ForecastItem> items = ForecastPaydaySplit.Items(allocation, Paydays, Today);

        // Assert
        await Assert.That(items).IsEmpty();
    }

    [Test]
    public async Task Items_NotSetUp_IsNothing()
    {
        // Act
        IEnumerable<ForecastItem> items = ForecastPaydaySplit.Items(new YourPaydayAllocation(), Paydays, Today);

        // Assert
        await Assert.That(items).IsEmpty();
    }

    private static YourPaydayAllocation Allocation(params AllocatedPaydayLine[] lines) => new()
    {
        IsSetUp = true,
        AccountId = AccountId,
        Lines = [.. lines.Select(static x => new PaydayAllocationLine
        {
            Id = x.LineId, Kind = x.Kind, Name = x.Name, Destination = x.Destination,
            DestinationAccountId = x.Destination == AllocationDestination.Account ? SaverId : null
        })],
        Payday = new AllocatedPayday { Lines = [.. lines] }
    };

    private static AllocatedPaydayLine Line(string name, AllocationDestination destination, decimal given,
        AllocationLineProgress progress) => new()
    {
        LineId = Guid.NewGuid(),
        Kind = AllocationLineKind.Elsewhere,
        Name = name,
        Destination = destination,
        Given = given,
        Progress = progress
    };

    [Test]
    public async Task Items_HouseholdPayMovingTheRestOn_TakesEachFromTheAccountItLeaves()
    {
        // Arrange
        Guid spendingId = Guid.NewGuid();

        YourPaydayAllocation allocation = new()
        {
            IsSetUp = true,
            AccountId = AccountId,
            RestAccountId = spendingId,
            Basis = AllocationBasis.HouseholdPay,
            Payday = new AllocatedPayday
            {
                Transfers =
                [
                    new PaydayTransfer
                    {
                        Id = spendingId, Kind = PaydayTransferKind.MoveOn, FromAccountId = AccountId,
                        ToAccountId = spendingId, Amount = 900m
                    },
                    new PaydayTransfer
                    {
                        Id = SaverId, Kind = PaydayTransferKind.ToAccount, FromAccountId = spendingId,
                        ToAccountId = SaverId, Amount = 200m
                    }
                ]
            }
        };

        // Act
        List<ForecastItem> today =
            [.. ForecastPaydaySplit.Items(allocation, Paydays, Today).Where(static x => x.On == Today)];

        // Assert
        await Assert.That(today.Select(static x => (x.AccountId, x.Amount, x.MovedTo))).IsEquivalentTo(
            [(AccountId, -900m, (Guid?)spendingId), (spendingId, -200m, SaverId)]);
    }

    [Test]
    public async Task Items_HouseholdPay_MovesYourShareAndBringsInTheirsAndOnlyWhatsLeftToday()
    {
        // Arrange, 150 of the 200 for the saver has moved
        Guid you = Guid.NewGuid();
        Guid mainId = Guid.NewGuid();

        YourPaydayAllocation allocation = new()
        {
            IsSetUp = true,
            AccountId = AccountId,
            Basis = AllocationBasis.HouseholdPay,
            Payday = new AllocatedPayday
            {
                People = [new PaydayPerson { MemberId = you, IsYou = true }],
                Transfers =
                [
                    new PaydayTransfer
                    {
                        Id = you, Kind = PaydayTransferKind.PayIn, FromAccountId = mainId, Amount = 1_000m
                    },
                    new PaydayTransfer
                    {
                        Id = Guid.NewGuid(), Kind = PaydayTransferKind.PayIn, FromAccountId = Guid.NewGuid(),
                        PersonName = "Sam", Amount = 800m
                    },
                    new PaydayTransfer
                    {
                        Id = SaverId, Kind = PaydayTransferKind.ToAccount, ToAccountId = SaverId, Amount = 200m,
                        Moved = 150m
                    }
                ]
            }
        };

        // Act
        List<ForecastItem> today =
            [.. ForecastPaydaySplit.Items(allocation, Paydays, Today).Where(static x => x.On == Today)];

        List<ForecastItem> all = [.. ForecastPaydaySplit.Items(allocation, Paydays, Today)];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(today.Select(static x => (x.AccountId, x.Amount, x.MovedTo))).IsEquivalentTo(
                [(mainId, -1_000m, (Guid?)AccountId), (AccountId, 800m, null), (AccountId, -50m, SaverId)]);

            await Assert.That(all.Count(static x => x.Amount == -200m)).IsEqualTo(Paydays.Length);
        }
    }
}
