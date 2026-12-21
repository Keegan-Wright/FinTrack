using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Account;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user when an account they watch goes below the amount they set for it, their own or one shared
/// with them. An account is watched by its balance less money still pending out, a card by the credit left, see
/// <see cref="PendingBalance.Watched"/>.
/// </summary>
/// <remarks>
/// Said as an account goes below, once until it's back above, see <see cref="NotificationSettings.RecordBalance"/>.
/// Keyed by when it went below, so each dip is said once however long it lasts, and pruning can't raise it again.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class BalanceNotices : ServiceBase<BalanceNotices>, ISyncNotices
{
    /// <summary>
    /// Where accounts are seen.
    /// </summary>
    public const string AccountsLink = "Accounts";

    private readonly TimeProvider _timeProvider;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="notifier">Raises notifications.</param>
    public BalanceNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BalanceNotices> logger,
        TimeProvider timeProvider, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        List<(BankAccount Account, decimal Watched, LowBalanceAlert Alert)> wentLow = [];
        Dictionary<Guid, string> labels;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            NotificationSettings? settings = await context.NotificationSettings.OwnedBy(UserId)
                .SingleOrDefaultAsync(cancellationToken);

            if (settings is null || settings.LowBalanceAlerts.Count == 0)
            {
                return;
            }

            AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

            List<BankAccount> accounts = await context.BankAccounts.InView(all).AsNoTracking()
                .ToListAsync(cancellationToken);

            labels = await all.LabelsAsync(context, cancellationToken);

            Dictionary<Guid, decimal> pendingOut =
                await PendingMoneyOut.ByAccountAsync(context, all, cancellationToken);

            wentLow = RecordBalances(settings, accounts, pendingOut);

            // Saved before telling them, so a failure part way leaves it said at most once
            await context.SaveChangesAsync(cancellationToken);
        }

        foreach ((BankAccount account, decimal watched, LowBalanceAlert alert) in wentLow)
        {
            string name = labels.GetValueOrDefault(account.Id, account.DisplayName);

            await _notifier.NotifyWithAmountsAsync(NotificationKind.LowBalance,
                $"low-balance:{account.Id:N}:{alert.LowSince:yyyyMMddHHmmss}",
                $"{name} is below {NoticeText.Money(alert.Below, account.Currency)}", $"{name} is running low",
                Message(account, watched), AccountsLink,
                cancellationToken);
        }
    }

    /// <summary>
    /// What the notice says the balance is, e.g. <c>Its balance after pending payments is £42.10.</c>
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="watched">The balance it's watched by.</param>
    private static string Message(BankAccount account, decimal watched)
    {
        if (account.Kind == BankAccountKind.Card)
        {
            return $"Its credit left is {NoticeText.Money(watched, account.Currency)}.";
        }

        return $"Its balance after pending payments is {NoticeText.Money(watched, account.Currency)}.";
    }

    /// <summary>
    /// Records each watched account's balance, see <see cref="PendingBalance.Watched"/>.
    /// </summary>
    /// <param name="settings">The user's notification settings.</param>
    /// <param name="accounts">The watched accounts.</param>
    /// <param name="pendingOut">The money pending out of each account, those with none left out.</param>
    /// <returns>The accounts that have just gone below, with that balance and their alert as it is now.</returns>
    private List<(BankAccount Account, decimal Watched, LowBalanceAlert Alert)> RecordBalances(
        NotificationSettings settings, List<BankAccount> accounts, Dictionary<Guid, decimal> pendingOut)
    {
        DateTime now = _timeProvider.UtcNow;
        List<(BankAccount Account, decimal Watched, LowBalanceAlert Alert)> wentLow = [];

        foreach (BankAccount account in accounts)
        {
            if (account.Balance is not { } balance)
            {
                continue;
            }

            decimal watched = PendingBalance.Watched(account.Kind, balance,
                pendingOut.GetValueOrDefault(account.Id));

            if (settings.RecordBalance(account.Id, watched, now))
            {
                LowBalanceAlert alert = settings.LowBalanceAlerts.Single(x => x.AccountId == account.Id);
                wentLow.Add((account, watched, alert));
            }
        }

        return wentLow;
    }
}
