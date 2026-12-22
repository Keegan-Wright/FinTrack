using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Account;

/// <inheritdoc cref="IAccountReader"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAccountReader>]
public class AccountReader : ServiceBase<AccountReader>, IAccountReader
{
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    public AccountReader(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<AccountReader> logger, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory,
        logger)
    {
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async Task<List<AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        Dictionary<Guid, string> sharedBy = await view.SharedByAsync(context, cancellationToken);
        Dictionary<Guid, string> jointWith = await view.JointWithAsync(context, cancellationToken);

        List<BankAccount> accounts = await context.BankAccounts.InView(view)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // A shared account's bank is its owner's connection
        List<Guid> connectionIds = accounts.Select(static x => x.ConnectionId).Distinct().ToList();

        Dictionary<Guid, string> banks = await context.BankConnections
            .Where(x => connectionIds.Contains(x.Id))
            .AsNoTracking()
            .Select(static x => new { x.Id, x.Name })
            .ToDictionaryAsync(static x => x.Id, static x => x.Name, cancellationToken);

        // A joint account whose shown copy has stopped syncing has the hidden copy's balance
        Dictionary<Guid, AccountBalance?> gapBalances =
            await JointAccountGaps.OpenGapBalancesAsync(context, view, cancellationToken);

        // Names are encrypted, so they're sorted once decrypted
        return accounts
            .Select(account =>
            {
                AccountBalance? balance = gapBalances.GetValueOrDefault(account.Id) ?? account.Balance;
                return new AccountInfo
                {
                    Id = account.Id,
                    ConnectionId = account.ConnectionId,
                    Name = account.DisplayName,
                    Bank = banks[account.ConnectionId],
                    IsCard = account.Kind == BankAccountKind.Card,
                    Type = account.AccountType,
                    Currency = account.Currency,
                    Balance = balance?.Current,
                    Available = balance?.Available,
                    BalanceAsOf = balance?.AsOf,
                    CreditLimit = balance?.CreditLimit,
                    CardEnding = account.Card.PartialNumber,
                    SharedBy = sharedBy.GetValueOrDefault(account.Id),
                    JointWith = jointWith.GetValueOrDefault(account.Id)
                };
            })
            .OrderBy(static x => x.Bank, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(static x => x.Id)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<List<RegularPayment>> GetRegularPaymentsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        // Their own copy of a joint account is included, though the other person's is the one shown
        List<BankAccount> accounts = await context.BankAccounts.OwnedBy(UserId)
            .Include(static x => x.StandingOrders)
            .Include(static x => x.DirectDebits)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<RegularPayment> payments = [];

        foreach (BankAccount account in accounts)
        {
            Guid shownId = view.ShownAs(account.Id);
            payments.AddRange(account.StandingOrders.Select(x => FromStandingOrder(shownId, x)));
            payments.AddRange(account.DirectDebits.Select(x => FromDirectDebit(shownId, x)));
        }

        return payments.OrderBy(static x => x.Payee, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// A standing order without its reference, which can hold an account or customer number.
    /// </summary>
    /// <param name="accountId">The account it's on, as the user sees it.</param>
    /// <param name="standingOrder">The standing order.</param>
    private static RegularPayment FromStandingOrder(Guid accountId, StandingOrder standingOrder)
    {
        DateTime? nextOn = DateOrNull(standingOrder.NextPaymentDate);

        return new RegularPayment
        {
            AccountId = accountId,
            Kind = RegularPaymentKind.StandingOrder,
            Payee = standingOrder.Payee,
            Status = standingOrder.Status,
            Frequency = StandingOrderFrequency.Parse(standingOrder.Frequency)?.ToString(),
            Currency = standingOrder.Currency,
            NextOn = nextOn,
            NextAmount = nextOn is null ? null : standingOrder.NextPaymentAmount,
            EndsOn = DateOrNull(standingOrder.FinalPaymentDate),
            AsOf = standingOrder.Timestamp
        };
    }

    /// <summary>
    /// A direct debit.
    /// </summary>
    /// <param name="accountId">The account it's on, as the user sees it.</param>
    /// <param name="directDebit">The direct debit.</param>
    private static RegularPayment FromDirectDebit(Guid accountId, DirectDebit directDebit)
    {
        DateTime? lastPaidOn = DateOrNull(directDebit.PreviousPaymentDate);

        return new RegularPayment
        {
            AccountId = accountId,
            Kind = RegularPaymentKind.DirectDebit,
            Payee = directDebit.Name,
            Status = directDebit.Status,
            Currency = directDebit.Currency,
            LastPaidOn = lastPaidOn,
            LastPaid = lastPaidOn is null ? null : directDebit.PreviousPaymentAmount,
            AsOf = directDebit.Timestamp
        };
    }

    /// <summary>
    /// A date, null for the empty one a bank that doesn't say leaves.
    /// </summary>
    /// <param name="date">The date.</param>
    private static DateTime? DateOrNull(DateTime date) => date.Year <= 1 ? null : date;
}
