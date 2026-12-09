using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.SettleUp;

/// <summary>
/// After a sync, settles up on its own with a payment from or to a household member for exactly what's owed, and
/// tells the user. Any other payment that may settle up is offered, and the user is told once about each.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class SettleUpNotices : ServiceBase<SettleUpNotices>, ISyncNotices
{
    /// <summary>
    /// The page the notifications open.
    /// </summary>
    public const string SettleUpLink = "SettleUp";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">Who the sync was for.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="notifier">Raises notifications.</param>
    public SettleUpNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SettleUpNotices> logger,
        TimeProvider timeProvider, INotifier notifier) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        List<(SettleUpPersonBook Person, SettlementPayment Payment)> settled = [];
        List<(SettleUpPersonBook Person, SettlementPayment Payment)> offered = [];
        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            List<SettleUpPersonBook> people = await SettleUpReader.ReadAsync(context, UserId,
                _timeProvider.LocalTimeZone, _timeProvider.Today, cancellationToken);

            foreach (SettleUpPersonBook person in people.Where(static x => x.Member is not null))
            {
                IReadOnlyList<SettlementPayment> offers = person.Offers;
                if (SettleUpBook.ExactMatch(person.Balance, offers) is { } exact)
                {
                    context.Settlements.Add(new Settlement(UserId, person.Member!.Id, exact.Direction, exact.Amount,
                        exact.On, exact.TransactionId, null, automatic: true));
                    settled.Add((person, exact));
                    continue;
                }

                offered.AddRange(offers.Select(x => (person, x)));
            }

            if (settled.Count > 0)
            {
                await context.SaveChangesAsync(cancellationToken);
            }
        }

        foreach ((SettleUpPersonBook person, SettlementPayment payment) in settled)
        {
            await NotifySettledAsync(person, payment, cancellationToken);
        }

        foreach ((SettleUpPersonBook person, SettlementPayment payment) in offered)
        {
            await NotifyOfferedAsync(person, payment, cancellationToken);
        }
    }

    /// <summary>
    /// Says a payment settled up on its own.
    /// </summary>
    /// <param name="person">Who with.</param>
    /// <param name="payment">The payment.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifySettledAsync(SettleUpPersonBook person, SettlementPayment payment,
        CancellationToken cancellationToken)
    {
        string title = $"{person.Name} settled up {NoticeText.Money(payment.Amount)}";
        string summary = $"{person.Name} settled up with you";
        if (payment.Direction == SettlementDirection.YouPaid)
        {
            title = $"You settled up {NoticeText.Money(payment.Amount)} with {person.Name}";
            summary = $"You settled up with {person.Name}";
        }

        await _notifier.NotifyWithAmountsAsync(NotificationKind.SettledUp, $"settled-up:{payment.TransactionId:N}",
            title, summary,
            $"{payment.Description} on {NoticeText.Day(payment.On)} was exactly what was owed, so you're square. " +
            "If it was for something else, remove it on Settle up.", SettleUpLink, cancellationToken);
    }

    /// <summary>
    /// Says a payment may settle up some of what's owed.
    /// </summary>
    /// <param name="person">Who with.</param>
    /// <param name="payment">The payment.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyOfferedAsync(SettleUpPersonBook person, SettlementPayment payment,
        CancellationToken cancellationToken)
    {
        string title = $"{NoticeText.Money(payment.Amount)} from {person.Name} may settle up";
        string summary = $"A payment from {person.Name} may settle up";
        string owed = $"{person.Name} owes you {NoticeText.Money(person.Balance)}";
        if (payment.Direction == SettlementDirection.YouPaid)
        {
            title = $"{NoticeText.Money(payment.Amount)} to {person.Name} may settle up";
            summary = $"A payment to {person.Name} may settle up";
            owed = $"You owe {person.Name} {NoticeText.Money(-person.Balance)}";
        }

        await _notifier.NotifyWithAmountsAsync(NotificationKind.SettleUpPaymentSeen,
            $"settle-up-payment:{payment.TransactionId:N}", title, summary,
            $"{payment.Description} on {NoticeText.Day(payment.On)}. {owed}. If it was for that, count it on " +
            "Settle up.", SettleUpLink, cancellationToken);
    }
}
