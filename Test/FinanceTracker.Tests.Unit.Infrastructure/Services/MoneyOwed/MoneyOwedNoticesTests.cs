using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure.MoneyOwed;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.MoneyOwed;

public class MoneyOwedNoticesTests : MoneyOwedTestBase
{
    private static readonly DateOnly PaidOn = DateOnly.FromDateTime(Paid);

    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Test]
    public async Task Notify_NotBackByItsDay_SaysItOnce()
    {
        // Arrange
        using CultureScope culture = new();
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        OwedMoney saved = await ExpectAsync(30m, "Sam", PaidOn);

        // Act
        await NotifyAsync(DateTime.UtcNow.AddDays(1));

        // Assert
        await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.MoneyBackLate,
            $"money-back-late:{saved.Id:N}", "£30.00 from Sam not back yet", "Money from Sam not back yet",
            $"For CONCERT TICKETS on {PaidOn:d MMMM}, due back by {PaidOn:d MMMM}. " +
            "If it came another way, tick it off.",
            MoneyOwedNotices.OwedLink, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Notify_CameInSinceTheLastSync_TicksItOffAndSaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        OwedMoney saved = await ExpectAsync(60m, null, PaidOn);
        await WithTransactionAsync("refund", "CONCERT TICKETS REFUND", 60m, Paid.AddHours(8));

        // Act
        await NotifyAsync(DateTime.UtcNow.AddDays(1));

        // Assert
        OwedMoney owed = await new MoneyOwedService(CurrentUserFor(Username), DbContextFactory,
                NullLogger<MoneyOwedService>.Instance, new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc))
            .GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.Id).IsEqualTo(saved.Id);
            await Assert.That(owed.BackOn).IsEqualTo(PaidOn);

            await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.MoneyCameBack,
                $"money-back:{saved.Id:N}", "£60.00 came back", "Money came back",
                $"For CONCERT TICKETS on {PaidOn:d MMMM}. It came in as CONCERT TICKETS REFUND on {PaidOn:d MMMM}.",
                MoneyOwedNotices.OwedLink, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_StillWithinItsDays_SaysNothing()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        await ExpectAsync(60m, null, PaidOn.AddDays(14));

        // Act
        await NotifyAsync(DateTime.UtcNow);

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private Task<OwedMoney> ExpectAsync(decimal amount, string? from, DateOnly dueOn) =>
        new MoneyOwedService(CurrentUserFor(Username), DbContextFactory, NullLogger<MoneyOwedService>.Instance,
                new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc))
            .ExpectAsync(new ExpectMoneyBack
            {
                TransactionId = Scenario.TransactionMappings["tickets"],
                Amount = amount,
                From = from,
                DueOn = dueOn
            }, CancellationToken);

    private Task NotifyAsync(DateTime now) =>
        new MoneyOwedNotices(CurrentUserFor(Username), DbContextFactory, NullLogger<MoneyOwedNotices>.Instance,
            new FixedTimeProvider(now, TimeZoneInfo.Utc), _notifier).NotifyAsync(CancellationToken);
}
