using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.EmergencyPacks;

/// <summary>
/// The reminder to make the pack again 6 months after the last one.
/// </summary>
public class EmergencyPackNoticesTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private static readonly DateTime Now = new(2027, 6, 21, 12, 0, 0, DateTimeKind.Utc);

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Before(Test)]
    public async Task SeedAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex));

    [Test]
    public async Task NotifyAsync_NeverMade_SaysNothing()
    {
        // Arrange
        await PackAsync(madeOn: null);

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await AssertNothingSaidAsync();
    }

    [Test]
    public async Task NotifyAsync_MadeUnderSixMonthsAgo_SaysNothing()
    {
        // Arrange
        await PackAsync(new DateOnly(2026, 12, 22));

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await AssertNothingSaidAsync();
    }

    [Test]
    public async Task NotifyAsync_MadeSixMonthsAgo_RemindsOnceForThatDate()
    {
        // Arrange
        await PackAsync(new DateOnly(2026, 12, 21));

        // Act
        await Notices().NotifyAsync(CancellationToken);

        // Assert
        await _notifier.Received(1).NotifyAsync(NotificationKind.EmergencyPackDue, "emergency-pack:20270621",
            "It's 6 months since you made your emergency pack", Arg.Any<string>(),
            EmergencyPackNotices.YourDataLink, Arg.Any<CancellationToken>());
    }

    private async Task AssertNothingSaidAsync() =>
        await _notifier.DidNotReceive().NotifyAsync(Arg.Any<NotificationKind>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());

    private async Task PackAsync(DateOnly? madeOn)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        EmergencyPack pack = new(Scenario.UserMappings[Alex]);

        if (madeOn is { } day)
        {
            pack.Made(day);
        }

        context.EmergencyPacks.Add(pack);
        await context.SaveChangesAsync(CancellationToken);
    }

    private EmergencyPackNotices Notices() =>
        new(CurrentUserFor(Alex), DbContextFactory, NullLogger<EmergencyPackNotices>.Instance,
            new FixedTimeProvider(Now), _notifier);
}
