using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Notifications;

public class PaydayAllocationNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateOnly PayDay = new(2026, 11, 28);

    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private readonly IPaydayAllocationService _paydayAllocationService = Substitute.For<IPaydayAllocationService>();

    [Before(Test)]
    public async Task SetUpAsync() => await Scenario.Do(s => s.UserScenario.WithUser(Username));

    [Test]
    public async Task Notify_MoneyInWithLinesToMove_SaysHowManyAndHowShort()
    {
        // Arrange
        using CultureScope culture = new();

        Returns(true, Payday(isExpected: false, shortBy: 50m, AllocationLineProgress.Waiting,
            AllocationLineProgress.Waiting, AllocationLineProgress.NothingToMove, AllocationLineProgress.Seen));

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.PaydayAllocationReady,
            "payday-allocation:2026-11-28", "Payday, £2,400.00 to share out", "Payday, your allocation is ready",
            "The money is in, 2 lines to move. £50.00 short of what the lines ask.",
            PaydayAllocationNotices.PaydayAllocationLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_OneLineToMoveAndNothingShort_SaysOneLine()
    {
        // Arrange
        using CultureScope culture = new();
        Returns(true, Payday(isExpected: false, shortBy: 0m, AllocationLineProgress.Waiting));

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.PaydayAllocationReady,
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), "The money is in, 1 line to move.",
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_MoneyNotInYet_SaysNothing()
    {
        // Arrange
        Returns(true, Payday(isExpected: true, shortBy: 0m, AllocationLineProgress.Waiting));

        // Act
        await NotifyAsync();

        // Assert
        await AssertNothingSaidAsync();
    }

    [Test]
    public async Task Notify_EveryLineMovedOrStaying_SaysNothing()
    {
        // Arrange
        Returns(true, Payday(isExpected: false, shortBy: 0m, AllocationLineProgress.Seen,
            AllocationLineProgress.ByHand, AllocationLineProgress.NothingToMove));

        // Act
        await NotifyAsync();

        // Assert
        await AssertNothingSaidAsync();
    }

    [Test]
    public async Task Notify_OnlyASuggestion_SaysNothing()
    {
        // Arrange
        Returns(false, Payday(isExpected: false, shortBy: 0m, AllocationLineProgress.Waiting));

        // Act
        await NotifyAsync();

        // Assert
        await AssertNothingSaidAsync();
    }

    /// <summary>
    /// This payday's allocation, shared out from £2,400 with lines as far on as <paramref name="progress"/>.
    /// </summary>
    private static AllocatedPayday Payday(bool isExpected, decimal shortBy,
        params AllocationLineProgress[] progress) => new()
    {
        PayDay = PayDay,
        NextPayDay = PayDay.AddMonths(1),
        Amount = 2400m,
        IsExpected = isExpected,
        ShortBy = shortBy,
        IsDone = progress.All(static x => x != AllocationLineProgress.Waiting),
        Lines = [.. progress.Select(static x => new AllocatedPaydayLine { LineId = Guid.NewGuid(), Progress = x })]
    };

    /// <summary>
    /// Has the service give <paramref name="payday"/>, set up or only suggested.
    /// </summary>
    private void Returns(bool isSetUp, AllocatedPayday payday) =>
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(new YourPaydayAllocation { IsSetUp = isSetUp, Payday = payday });

    private Task<bool> AssertNothingSaidAsync() =>
        _notifier.DidNotReceive().NotifyWithAmountsAsync(Arg.Any<NotificationKind>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());

    private Task NotifyAsync() =>
        new PaydayAllocationNotices(CurrentUserFor(Username), DbContextFactory,
            NullLogger<PaydayAllocationNotices>.Instance, _paydayAllocationService, _notifier)
            .NotifyAsync(CancellationToken);

    [Test]
    public async Task Notify_HouseholdsPay_SaysHowManyTransfersToMake()
    {
        // Arrange
        using CultureScope culture = new();

        Returns(true, new AllocatedPayday
        {
            PayDay = PayDay,
            Amount = 2_400m,
            Transfers =
            [
                new PaydayTransfer { Id = Guid.NewGuid() }, new PaydayTransfer { Id = Guid.NewGuid() },
                new PaydayTransfer { Id = Guid.NewGuid(), Progress = AllocationLineProgress.Seen }
            ]
        });

        // Act
        await NotifyAsync();

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.PaydayAllocationReady,
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), "The money is in, 2 transfers to make.",
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }
}
