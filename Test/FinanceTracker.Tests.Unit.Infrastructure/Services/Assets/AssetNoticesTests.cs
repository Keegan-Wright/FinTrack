using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Assets;

public class AssetNoticesTests : InfrastructureTestBase
{
    private const string Username = "primary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Before(Test)]
    public async Task SeedUserAsync() => await Scenario.Do(s => s.UserScenario.WithUser(Username));

    [Test]
    public async Task Notify_DueANewValue_RemindsOnceForItsLatestValue()
    {
        // Arrange
        using CultureScope culture = new();
        Asset pension = await AddAsync("Pension", new DateOnly(2026, 8, 2), remindEveryMonths: 3);

        // Act
        await BuildSubject().NotifyAsync(CancellationToken);

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.AssetValueDue,
            $"asset-value:{pension.Id:N}:20260802", "Time to update Pension's value", "Time to update Pension's value",
            "It was last valued at £40,000.00 on 2 August. Update it on the Net worth page so your net worth stays right.",
            AssetNotices.NetWorthLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_NotDueYetOrNoReminder_SaysNothing()
    {
        // Arrange
        await AddAsync("Pension", new DateOnly(2026, 8, 3), remindEveryMonths: 3);
        await AddAsync("Car", new DateOnly(2020, 1, 1), remindEveryMonths: null);

        // Act
        await BuildSubject().NotifyAsync(CancellationToken);

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private async Task<Asset> AddAsync(string name, DateOnly valuedOn, int? remindEveryMonths)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Asset asset = new(Scenario.UserMappings[Username], name, AssetKind.Pension, 40_000m, valuedOn,
            remindEveryMonths);
        context.Assets.Add(asset);
        await context.SaveChangesAsync(CancellationToken);
        return asset;
    }

    private AssetNotices BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<AssetNotices>.Instance,
            new FixedTimeProvider(Now, TimeZoneInfo.Utc), _notifier);
}
