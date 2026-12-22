using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.SettleUp;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.SettleUp;

public class SettleUpNoticesTests : SettleUpTestBase
{
    private readonly INotifier _notifier = Substitute.For<INotifier>();

    [Test]
    public async Task Notify_APaymentForExactlyWhatsOwed_SettlesUpAndSaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);
        await WithTransactionAsync("in", "SAM OTHER", 20m);
        await WithMemberAsync("in", samId);

        // Act
        await NotifyAsync();

        // Assert
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings["in"];

        using (Assert.Multiple())
        {
            await Assert.That(sam.Balance).IsEqualTo(0m);
            await Assert.That(sam.Entries.Single(static x => x.SettlementId is not null).Automatic).IsTrue();

            await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.SettledUp,
                $"settled-up:{transactionId:N}", "Sam Other settled up £20.00", "Sam Other settled up with you",
                $"SAM OTHER on {PaidOn:d MMMM} was exactly what was owed, so you're square. If it was for " +
                "something else, remove it on Settle up.", SettleUpNotices.SettleUpLink,
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_APaymentForPartOfIt_OffersIt()
    {
        // Arrange
        using CultureScope culture = new();
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("shop", "SUPERMARKET", -40m);
        await HalveWithAsync("shop", samId);
        await WithTransactionAsync("in", "SAM OTHER", 15m);
        await WithMemberAsync("in", samId);

        // Act
        await NotifyAsync();

        // Assert
        SettleUpPerson sam = await Subject().GetPeopleAsync(CancellationToken).SingleAsync(CancellationToken);
        Guid transactionId = Scenario.TransactionMappings["in"];

        using (Assert.Multiple())
        {
            await Assert.That(sam.Balance).IsEqualTo(20m);

            await _notifier.Received(1).NotifyWithAmountsAsync(NotificationKind.SettleUpPaymentSeen,
                $"settle-up-payment:{transactionId:N}", "£15.00 from Sam Other may settle up",
                "A payment from Sam Other may settle up",
                $"SAM OTHER on {PaidOn:d MMMM}. Sam Other owes you £20.00. If it was for that, count it on " +
                "Settle up.", SettleUpNotices.SettleUpLink, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Notify_NothingOwed_SaysNothing()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings[Sam];
        await WithTransactionAsync("in", "SAM OTHER", 15m);
        await WithMemberAsync("in", samId);

        // Act
        await NotifyAsync();

        // Assert
        await Assert.That(_notifier.ReceivedCalls()).IsEmpty();
    }

    private Task NotifyAsync() =>
        new SettleUpNotices(CurrentUserFor(Username), DbContextFactory, NullLogger<SettleUpNotices>.Instance,
            new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc), _notifier).NotifyAsync(CancellationToken);
}
