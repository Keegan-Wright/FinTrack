using System.ComponentModel;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// Tools for the user's banks and accounts.
/// </summary>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="openBankingService">Reads the bank connections, the same as the accounts page.</param>
/// <param name="filterCheck">Checks the accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class AccountTools(IAccountReader accountReader, IOpenBankingService openBankingService,
    IFilterCheck filterCheck, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with the accounts.
    /// </summary>
    private const string HowBalancesRead =
        "Balances are from the day in balanceOn, and one that's missing isn't known rather than zero. A card's is " +
        "what's owed, as a negative amount. Accounts with sharedBy belong to that person.";

    /// <summary>
    /// Goes with the banks.
    /// </summary>
    private const string HowConnectionsRead =
        "A Lapsed connection has stopped updating until the user renews it, so its accounts are out of date. A bank " +
        "without a connection is another person's, behind accounts they share.";

    /// <summary>
    /// Goes with the regular payments.
    /// </summary>
    private const string HowUpToDate =
        "Banks only release these when the user connects or renews, so they're as of asOf and may have changed. " +
        OwnOnly + " " + ToolText.FromBanks;

    /// <summary>
    /// Goes with no regular payments.
    /// </summary>
    private const string NoPayments =
        "The banks have given FinTrack no standing orders or direct debits there. They only do so just after the " +
        "user connects or renews, so there may be some. Say that, rather than that there are none. " + OwnOnly;

    /// <summary>
    /// Says whose they are.
    /// </summary>
    private const string OwnOnly =
        "These are on the user's own accounts. For accounts another person shares use list_bills.";

    /// <summary>
    /// The user's accounts.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("list_accounts")]
    [Description("Lists the user's accounts and cards with their bank, type and latest balance. Use it for balances, " +
        "and to turn an account's name into an id for the other tools.")]
    public async Task<AccountList> ListAccountsAsync(CancellationToken cancellationToken = default)
    {
        List<AccountInfo> accounts = await accountReader.GetAccountsAsync(cancellationToken);

        List<AccountSummary> summaries = accounts.ConvertAll(x => new AccountSummary(x.Id, x.Name, x.Bank, x.Type,
            x.Currency, x.Balance, x.Available, LocalDay.OrNull(timeProvider, x.BalanceAsOf), x.CreditLimit,
            x.CardEnding, x.SharedBy, x.JointWith));

        return new AccountList(summaries, accounts.Count == 0 ? ToolText.NoneKept("accounts") : HowBalancesRead,
            pageLinks.For(ToolLinks.Accounts));
    }

    /// <summary>
    /// The user's banks.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("list_banks")]
    [Description("Lists the banks the user has connected, the accounts with each, and whether each connection is " +
        "still updating and when it has to be renewed.")]
    public async Task<BankList> ListBanksAsync(CancellationToken cancellationToken = default)
    {
        List<AccountInfo> accounts = await accountReader.GetAccountsAsync(cancellationToken);
        List<BankSummary> banks = [];
        HashSet<Guid> own = [];

        await foreach (BankConnectionSummary connection in openBankingService.GetConnectionsAsync(cancellationToken))
        {
            own.Add(connection.ConnectionId);
            List<AccountInfo> withIt = accounts.FindAll(x => x.ConnectionId == connection.ConnectionId);

            banks.Add(new BankSummary(connection.Name, NamesOf(withIt), connection.ConsentState,
                LocalDay.Of(timeProvider, connection.ConsentExpiresAt),
                LocalDay.OrNull(timeProvider, connection.RecurringPaymentsUpdatedAt)));
        }

        // Another person's, so only its name
        foreach (IGrouping<Guid, AccountInfo> shared in accounts

            .Where(x => !own.Contains(x.ConnectionId))
            .GroupBy(static x => x.ConnectionId))
        {
            banks.Add(new BankSummary(shared.First().Bank, NamesOf(shared), null, null, null));
        }

        return new BankList(banks, banks.Count == 0 ? ToolText.NoneKept("banks") : HowConnectionsRead,
            pageLinks.For(ToolLinks.Accounts));
    }

    /// <summary>
    /// The standing orders and direct debits on the user's accounts.
    /// </summary>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The payments, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have.</returns>
    [AiTool("get_regular_payments")]
    [Description("Lists the standing orders and direct debits set up on the user's own accounts, as their banks " +
        "report them. For bills and subscriptions with what's due and paid use list_bills and get_bills.")]
    public async Task<object> GetRegularPaymentsAsync(
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        Dictionary<Guid, AccountInfo> accounts = (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id);

        List<RegularPaymentFound> found = [];

        foreach (RegularPayment payment in await accountReader.GetRegularPaymentsAsync(cancellationToken))
        {
            if (filters.AccountIds?.Contains(payment.AccountId) != false
                && accounts.TryGetValue(payment.AccountId, out AccountInfo? account))
            {
                found.Add(ToFound(payment, account));
            }
        }

        return new RegularPaymentList(found.Take(ToolText.MostRows).ToList(), found.Count > ToolText.MostRows,
            found.Count == 0 ? NoPayments : HowUpToDate, pageLinks.For(ToolLinks.Bills))
        {
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// What a model sees of a regular payment.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <param name="account">The account it's on.</param>
    private RegularPaymentFound ToFound(RegularPayment payment, AccountInfo account) => new(payment.Kind,
        payment.Payee, account.Name, account.Bank, payment.Status, payment.Frequency,
        LocalDay.OrNull(timeProvider, payment.NextOn), payment.NextAmount,
        LocalDay.OrNull(timeProvider, payment.LastPaidOn), payment.LastPaid,
        LocalDay.OrNull(timeProvider, payment.EndsOn), LocalDay.Of(timeProvider, payment.AsOf));

    /// <summary>
    /// Accounts by name, saying who shares any that are another person's.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    private static List<string> NamesOf(IEnumerable<AccountInfo> accounts)
    {
        List<string> names = [];

        foreach (AccountInfo account in accounts)
        {
            names.Add(account.SharedBy is { Length: > 0 } sharedBy
                ? $"{account.Name} (shared by {sharedBy})"
                : account.Name);
        }

        return names;
    }
}
