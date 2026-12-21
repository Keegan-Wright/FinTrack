using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Renewals;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user about their bills. One gone unpaid past its due date, one paid a different amount than
/// expected, one coming up within the days they asked to be reminded, a yearly one renewing soon, and a free trial or
/// contract ending. Those shared with them too, see
/// <see cref="SharedBills"/>, by their own settings, whichever view they chose.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class BillNotices : ServiceBase<BillNotices>, ISyncNotices
{
    /// <summary>
    /// Where bills are dealt with.
    /// </summary>
    public const string BillsLink = "Bills";

    /// <summary>
    /// How far back a late or changed payment is still said. Well inside
    /// <see cref="NotificationRetention.ReadKeptFor"/>, so a pruned notice isn't raised again.
    /// </summary>
    public const int LookBackDays = 30;

    /// <summary>
    /// How many days before a yearly bill renews to say so, time to check the price or shop around.
    /// </summary>
    public const int RenewsDays = 14;

    /// <summary>
    /// How many days before a free trial ends to say so, time to cancel before it costs.
    /// </summary>
    public const int TrialDays = 2;

    /// <summary>
    /// How many days before a contract ends to say so, five weeks, time to shop around.
    /// </summary>
    public const int ContractDays = 35;

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="notifier">Raises notifications.</param>
    public BillNotices(ICurrentUser currentUser, IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<BillNotices> logger, TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<VisibleItem<Bill>> bills;
        List<BankTransaction> payments;
        Dictionary<Guid, BankAccount> accounts;
        int reminderDays;
        HashSet<Guid> renewedBills;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);
            bills = await SharedBills.ForAsync(context, UserId, all, cancellationToken);
            payments = await SharedBills.PaymentsAsync(context, bills, cancellationToken);

            accounts = await context.BankAccounts.InView(all).AsNoTracking()
                .ToDictionaryAsync(static x => x.Id, cancellationToken);

            reminderDays = await ReminderDaysAsync(context, cancellationToken);

            // A renewal linked to a bill reminds instead, so the user hears once
            renewedBills = (await SharedRenewals.ForAsync(context, UserId, justMe: false, cancellationToken))
                .Where(static x => x.Item.BillId is not null)
                .Select(static x => x.Item.BillId!.Value)
                .ToHashSet();
        }

        foreach (VisibleItem<Bill> bill in bills)
        {
            // Null for a bill shared with them paid from an account they can't see, which isn't named
            BankAccount? account = accounts.GetValueOrDefault(bill.Item.AccountId);
            await NotifyPastAsync(bill, account, payments, today, timeZone, cancellationToken);
            await RemindAsync(bill, account, payments, reminderDays, today, timeZone, cancellationToken);
            await NotifyEndingAsync(bill, today, renewedBills.Contains(bill.Item.Id), cancellationToken);
        }
    }

    /// <summary>
    /// Says a running yearly bill renews within <see cref="RenewsDays"/>, a free trial ends within
    /// <see cref="TrialDays"/>, and a contract ends within <see cref="ContractDays"/>. Each once for its date.
    /// </summary>
    /// <param name="visible">The bill, as the user sees it.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="hasRenewal">Whether a renewal is linked to it, which says when it renews or ends instead.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyEndingAsync(VisibleItem<Bill> visible, DateOnly today, bool hasRenewal,
        CancellationToken cancellationToken)
    {
        Bill bill = visible.Item;
        string name = NoticeText.Named(bill.Name, visible.SharedBy);

        if (!hasRenewal && bill.Frequency == BillFrequency.Yearly && bill.NextDue(today) is { } renews &&
            IsWithin(renews, today, RenewsDays))
        {
            string title = $"{name} renews {NoticeText.DueIn(renews, today)}";

            await _notifier.NotifyWithAmountsAsync(NotificationKind.YearlyBillRenews, Key("bill-renews", bill, renews),
                title, title,
                $"It was {NoticeText.Money(bill.ExpectedOn(renews))} last time. Check the price or shop around first.",
                BillsLink, cancellationToken);
        }

        if (bill.HasEnded)
        {
            return;
        }

        if (bill.TrialEndsOn is { } trialEnds && IsWithin(trialEnds, today, TrialDays))
        {
            string title = $"{name}'s free trial ends {NoticeText.DueIn(trialEnds, today)}";

            await _notifier.NotifyWithAmountsAsync(NotificationKind.TrialEnds, Key("bill-trial", bill, trialEnds),
                title, title,
                $"Then it costs {NoticeText.Money(bill.ExpectedAmount)}. Cancel before then if you don't want it.",
                BillsLink, cancellationToken);
        }

        if (!hasRenewal && bill.ContractEndsOn is { } contractEnds && IsWithin(contractEnds, today, ContractDays))
        {
            // The title says no amount, nor does the message
            string title = $"{name}'s contract ends on {NoticeText.Day(contractEnds)}";

            await _notifier.NotifyWithAmountsAsync(NotificationKind.ContractEnds,
                Key("bill-contract", bill, contractEnds), title, title,
                "Shop around before it rolls onto a new rate.", BillsLink, cancellationToken);
        }
    }

    /// <summary>
    /// Whether <paramref name="day"/> is from today to <paramref name="days"/> ahead.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="days">How many days ahead.</param>
    private static bool IsWithin(DateOnly day, DateOnly today, int days) =>
        day >= today && day.DayNumber - today.DayNumber <= days;

    /// <summary>
    /// Says each recent period that went unpaid or was paid a different amount. Only periods due since the bill was
    /// added, so adding one doesn't bring up its past.
    /// </summary>
    /// <param name="visible">The bill, as the user sees it.</param>
    /// <param name="account">The account.</param>
    /// <param name="payments">The bill's payments.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyPastAsync(VisibleItem<Bill> visible, BankAccount? account, List<BankTransaction> payments,
        DateOnly today, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        Bill bill = visible.Item;
        string name = NoticeText.Named(bill.Name, visible.SharedBy);
        DateOnly from = today.AddDays(-LookBackDays);
        DateOnly added = bill.Created.LocalDayIn(timeZone);

        if (added > from)
        {
            from = added;
        }

        foreach (BillPeriod period in BillCalculator.Periods(bill, payments, from, today, timeZone, today))
        {
            if (period.State == BillState.Late)
            {
                // The title says no amount, the message does
                string title = $"{name} hasn't been paid";

                await _notifier.NotifyWithAmountsAsync(NotificationKind.BillLate, Key("bill-late", bill, period.Due),
                    title, title,
                    $"{NoticeText.Money(period.Expected)} was due {FromAccount(account)}on " +
                    $"{NoticeText.Day(period.Due)}.",
                    BillsLink, cancellationToken);
            }

            if (period.State == BillState.Changed)
            {
                await _notifier.NotifyWithAmountsAsync(NotificationKind.BillChanged,
                    Key("bill-changed", bill, period.Due),
                    $"{name} was {NoticeText.Money(period.Paid)}", $"{name} was a different amount",
                    $"{NoticeText.Money(period.Expected)} was expected for {NoticeText.Day(period.Due)}.",
                    BillsLink, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Reminds them of each period due within <paramref name="reminderDays"/> that isn't paid yet, saying when the
    /// account's available balance won't cover it.
    /// </summary>
    /// <param name="visible">The bill, as the user sees it.</param>
    /// <param name="account">The account.</param>
    /// <param name="payments">The bill's payments.</param>
    /// <param name="reminderDays">How many days ahead to remind.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RemindAsync(VisibleItem<Bill> visible, BankAccount? account, List<BankTransaction> payments,
        int reminderDays, DateOnly today, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        Bill bill = visible.Item;
        DateOnly to = today.AddDays(reminderDays);

        foreach (BillPeriod period in BillCalculator.Periods(bill, payments, today, to, timeZone, today))
        {
            if (period.State != BillState.Upcoming)
            {
                continue;
            }

            string message = $"{NoticeText.Money(period.Expected)} goes out {FromAccount(account)}on " +
                             $"{NoticeText.Day(period.Due)}.{WontCover(account, period.Expected)}";

            // The title says no amount, the message does
            string title =
                $"{NoticeText.Named(bill.Name, visible.SharedBy)} is due {NoticeText.DueIn(period.Due, today)}";

            await _notifier.NotifyWithAmountsAsync(NotificationKind.BillDueSoon, Key("bill-due", bill, period.Due),
                title, title, message, BillsLink, cancellationToken);
        }
    }

    /// <summary>
    /// Where it's paid from with a space after, e.g. <c>from Everyday </c>, nothing when the account is gone.
    /// </summary>
    /// <param name="account">The account.</param>
    private static string FromAccount(BankAccount? account)
    {
        if (account is null)
        {
            return "";
        }

        return $"from {account.DisplayName} ";
    }

    /// <summary>
    /// A warning when the account's available balance is less than <paramref name="expected"/>, nothing otherwise.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="expected">What the bill is expected to cost.</param>
    private static string WontCover(BankAccount? account, decimal expected)
    {
        if (account?.Balance is not { } balance || balance.Available >= expected)
        {
            return "";
        }

        return $" Its available balance of {NoticeText.Money(balance.Available)} won't cover it.";
    }

    /// <summary>
    /// Keyed by the bill and the due date, so each period is said once.
    /// </summary>
    /// <param name="what">What the notification is about.</param>
    /// <param name="bill">The bill.</param>
    /// <param name="due">The period's due date.</param>
    private static string Key(string what, Bill bill, DateOnly due) => $"{what}:{bill.Id:N}:{due:yyyyMMdd}";

    /// <summary>
    /// How many days ahead the user is reminded of bills, the default when they've never changed it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<int> ReminderDaysAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        NotificationSettings? settings = await context.NotificationSettings.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        return settings?.BillReminderDays ?? NotificationSettings.DefaultBillReminderDays;
    }
}
