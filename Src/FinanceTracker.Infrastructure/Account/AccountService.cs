using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Account;

/// <inheritdoc cref="IAccountService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAccountService>]
public class AccountService : ServiceBase<AccountService>, IAccountService
{
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public AccountService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<AccountService> logger, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory,
        logger)
    {
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<AccountAndTransactions> GetAccountsAndMostRecentTransactionsAsync(
        int transactionsToReturn,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        Dictionary<Guid, string> sharedBy = await view.SharedByAsync(context, cancellationToken);
        Dictionary<Guid, string> jointWith = await view.JointWithAsync(context, cancellationToken);

        List<BankAccount> accounts = await context.BankAccounts.InView(view)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // The connections behind the accounts in view, a shared account's being its owner's
        List<Guid> connectionIds = accounts.Select(static x => x.ConnectionId).Distinct().ToList();

        Dictionary<Guid, BankConnection> connections = await context.BankConnections
            .Where(x => connectionIds.Contains(x.Id))
            .AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, cancellationToken);

        ILookup<Guid, BankTransaction> transactions =
            await NewestTransactionsAsync(context, view, accounts, transactionsToReturn, cancellationToken);

        // A joint account whose shown copy has stopped syncing has the hidden copy's balance
        Dictionary<Guid, AccountBalance?> gapBalances =
            await JointAccountGaps.OpenGapBalancesAsync(context, view, cancellationToken);

        Dictionary<Guid, decimal> pendingOut = await PendingMoneyOut.ByAccountAsync(context, view, cancellationToken);

        foreach (BankAccount account in accounts)
        {
            AccountBalance? balance = gapBalances.GetValueOrDefault(account.Id) ?? account.Balance;

            decimal pending = pendingOut.GetValueOrDefault(account.Id);
            decimal afterPending = balance is null ? -pending : PendingBalance.AfterPending(balance, pending);

            yield return new AccountAndTransactions
            {
                AccountId = account.Id,
                AccountBalance = balance?.Current ?? 0,
                AccountName = account.DisplayName,
                Currency = account.Currency,
                SharedBy = sharedBy.GetValueOrDefault(account.Id),
                JointWith = jointWith.GetValueOrDefault(account.Id),
                AccountType = account.AccountType,
                IsSavings = account.IsSavings,
                IsIsa = account.IsIsa,
                CanChangeSavings = view.OwnAccountIds.Contains(account.Id) && !AccountTypes.IsCard(account.AccountType),
                AvailableBalance = balance?.Available ?? 0,
                PendingOut = pending,
                BalanceAfterPending = afterPending,
                CardEnding = account.Card.PartialNumber,
                CreditLimit = balance?.CreditLimit,
                ProviderName = connections[account.ConnectionId].Name,
                Logo = connections[account.ConnectionId].Logo,
                Transactions = transactions[account.Id]
                    .OrderByDescending(static x => x.OccurredAt)
                    .ThenByDescending(static x => x.Id)
                    .Take(transactionsToReturn)
                    .Select(transaction => new AccountTransaction
                    {
                        Amount = transaction.Amount,
                        Description = view.DescriptionOf(transaction),
                        Status = transaction.IsPending ? "Pending" : "Complete",
                        Time = transaction.OccurredAt
                    }).ToImmutableList()
            };
        }
    }

    /// <inheritdoc/>
    public async Task ChangeSavingsAsync(Guid accountId, ChangeAccountSavings request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankAccount account = await context.BankAccounts
            .Where(x => x.UserId == UserId)
            .SingleOrNotFoundAsync(x => x.Id == accountId, "account", cancellationToken);

        account.ChooseSavings(request.IsSavings);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed savings on", "account", accountId);
    }

    /// <inheritdoc/>
    public async Task ChangeIsaAsync(Guid accountId, ChangeAccountIsa request, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankAccount account = await context.BankAccounts
            .Where(x => x.UserId == UserId)
            .SingleOrNotFoundAsync(x => x.Id == accountId, "account", cancellationToken);

        account.ChooseIsa(request.IsIsa);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed ISA on", "account", accountId);
    }

    /// <summary>
    /// How far back each look for the newest transactions goes, in days, before looking at everything. Most accounts
    /// have enough in the first, so the years before it aren't read and decrypted.
    /// </summary>
    private static readonly int[] LookBackDays = [35, 400];

    /// <summary>
    /// At least the newest <paramref name="count"/> transactions of each account in view, by the account they're shown
    /// as. A hidden copy's filling a joint account's gap are the shown copy's. Nothing when none are wanted.
    /// </summary>
    /// <remarks>
    /// Encrypted timestamps sort by ciphertext in SQL, so the newest are picked after decryption. Each look goes
    /// further back through the day index, see <see cref="LookBackDays"/>, until every account has enough or there's
    /// no more to read.
    /// </remarks>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts in the user's view.</param>
    /// <param name="accounts">The accounts shown.</param>
    /// <param name="count">How many each account needs.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<ILookup<Guid, BankTransaction>> NewestTransactionsAsync(FinanceTrackerContext context,
        AccountsInView view, List<BankAccount> accounts, int count, CancellationToken cancellationToken)
    {
        if (count <= 0)
        {
            return Array.Empty<BankTransaction>().ToLookup(static x => x.AccountId);
        }

        DateTime now = context.TimeProvider.GetUtcNow().UtcDateTime;

        foreach (int days in LookBackDays)
        {
            ILookup<Guid, BankTransaction> recent =
                await TransactionsInViewAsync(context, view, now.AddDays(-days), cancellationToken);

            if (accounts.All(account => recent[account.Id].Count() >= count))
            {
                return recent;
            }
        }

        return await TransactionsInViewAsync(context, view, null, cancellationToken);
    }

    /// <summary>
    /// The transactions in view from <paramref name="from"/>, all of them when it's null, by the account they're
    /// shown as.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts in the user's view.</param>
    /// <param name="from">The first day, null for all of them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<ILookup<Guid, BankTransaction>> TransactionsInViewAsync(FinanceTrackerContext context,
        AccountsInView view, DateTime? from, CancellationToken cancellationToken)
    {
        List<BankTransaction> transactions = await context.BankTransactions.InView(view)
            .WhereEncryptedDayWithin(x => x.OccurredAt, from, null, context)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return transactions.ToLookup(x => view.ShownAs(x.AccountId));
    }
}
