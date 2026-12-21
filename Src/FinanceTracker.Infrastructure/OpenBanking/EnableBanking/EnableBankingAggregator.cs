using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <summary>
/// Reaches banks through Enable Banking, mapping its answers into FinTrack's shapes.
/// </summary>
/// <remarks>
/// <para>
/// Enable Banking has no access or refresh tokens. Consenting gives a session that lasts until the consent ends, so the
/// session's id stands in for both, and "refreshing" checks the session is still authorised.
/// </para>
/// <para>
/// Account ids change with each session, so accounts are known by the hash Enable Banking keeps the same across
/// sessions, and looked up in the session when they're read. Renewing the consent keeps the same accounts.
/// </para>
/// <para>
/// Enable Banking doesn't give standing orders or direct debits, and cards come back as card accounts, which aren't
/// synced yet. Many banks allow only a few background reads a day, so the transactions of every status come in one
/// call and the pending ones are kept for when they're asked for.
/// </para>
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBankAggregator>]
public sealed class EnableBankingAggregator : IBankAggregator
{
    /// <summary>
    /// The session status while its accounts can be read.
    /// </summary>
    private const string AuthorisedStatus = "AUTHORIZED";

    /// <summary>
    /// Only personal accounts are connected.
    /// </summary>
    private const string PersonalAccounts = "personal";

    /// <summary>
    /// A settled transaction's status.
    /// </summary>
    private const string BookedStatus = "BOOK";

    /// <summary>
    /// What a consent covers. Enable Banking's always covers the accounts, their balances and transactions.
    /// </summary>
    private static readonly string[] GrantedScopes = ["accounts", "balance", "transactions"];

    /// <summary>
    /// The statuses of a transaction that hasn't settled.
    /// </summary>
    private static readonly string[] PendingStatuses = ["PDNG", "HOLD"];

    /// <summary>
    /// How long a consent lasts when the bank doesn't say how long it may.
    /// </summary>
    private static readonly TimeSpan DefaultConsentLength = TimeSpan.FromDays(90);

    /// <summary>
    /// Taken off the longest a consent may last, so the bank doesn't refuse one whose clock is a little ahead.
    /// </summary>
    private static readonly TimeSpan ConsentLengthMargin = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How far back pending transactions are looked for, when they weren't read with the settled ones.
    /// </summary>
    private static readonly TimeSpan PendingLookBack = TimeSpan.FromDays(30);

    private readonly IEnableBankingApiService _enableBankingApiService;
    private readonly EnableBankingConfiguration _enableBankingConfiguration;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Each session's account ids, by the hash that lasts across sessions.
    /// </summary>
    private readonly Dictionary<string, Dictionary<string, string>> _accountUidsBySession = new(StringComparer.Ordinal);

    /// <summary>
    /// The pending transactions read with an account's settled ones, by the account's id in its session.
    /// </summary>
    private readonly Dictionary<string, List<EnableBankingTransaction>> _pendingByAccountUid =
        new(StringComparer.Ordinal);

    /// <param name="enableBankingApiService">Calls Enable Banking.</param>
    /// <param name="enableBankingConfiguration">Enable Banking's settings.</param>
    /// <param name="timeProvider">The clock.</param>
    public EnableBankingAggregator(IEnableBankingApiService enableBankingApiService,
        EnableBankingConfiguration enableBankingConfiguration, TimeProvider timeProvider)
    {
        _enableBankingApiService = enableBankingApiService;
        _enableBankingConfiguration = enableBankingConfiguration;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public BankAggregator Kind => BankAggregator.EnableBanking;

    /// <inheritdoc/>
    public bool IsConfigured => _enableBankingConfiguration.IsConfigured;

    /// <inheritdoc/>
    public bool ConnectsOneBankAtATime => true;

    /// <inheritdoc/>
    public bool GivesRecurringPayments => false;

    /// <inheritdoc/>
    public async IAsyncEnumerable<OpenBankingProvider> GetBanksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        List<string?> countries = [.. _enableBankingConfiguration.Countries];

        if (countries.Count == 0)
        {
            countries.Add(null);
        }

        foreach (string? country in countries)
        {
            List<EnableBankingBank> banks = await _enableBankingApiService.GetBanksAsync(country, cancellationToken);

            foreach (EnableBankingBank bank in banks)
            {
                yield return bank.ToProvider(GrantedScopes);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>Enable Banking consents to one bank at a time, and always to its balances and transactions.</remarks>
    public async Task<string> GetAuthUrlAsync(IEnumerable<string> providerIds, IEnumerable<string> scopes,
        string state, CancellationToken cancellationToken)
    {
        List<string> banks = [.. providerIds];

        if (banks.Count != 1)
        {
            throw new ArgumentException("Enable Banking connects one bank at a time.", nameof(providerIds));
        }

        return await StartAuthorisationAsync(EnableBankingBankId.Parse(banks[0]), state, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<AggregatorTokens> ExchangeCodeAsync(string accessCode, CancellationToken cancellationToken)
    {
        EnableBankingSession session =
            await _enableBankingApiService.AuthoriseSessionAsync(accessCode, cancellationToken);

        RememberAccounts(session.SessionId,
            session.Accounts.Select(static x => new EnableBankingSessionAccount
            {
                Uid = x.Uid,
                IdentificationHash = x.IdentificationHash
            }));

        return Tokens(session.SessionId, session.Access.ValidUntil);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The session can't be read any more.</exception>
    public async Task<AggregatorTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        EnableBankingSessionStatus session = await _enableBankingApiService.GetSessionAsync(refreshToken,
            cancellationToken);

        if (session.Status != AuthorisedStatus)
        {
            throw new InvalidOperationException(
                $"The Enable Banking session is {session.Status}, the bank has to be connected again.");
        }

        return Tokens(refreshToken, session.Access.ValidUntil);
    }

    /// <inheritdoc/>
    /// <remarks>The session id stands in for the refresh token.</remarks>
    public Task RevokeAsync(string refreshToken, CancellationToken cancellationToken) =>
        _enableBankingApiService.DeleteSessionAsync(refreshToken, cancellationToken);

    /// <inheritdoc/>
    /// <remarks>A new consent at the session's bank. Its accounts are the same ones, known by their hashes.</remarks>
    public async Task<string> GetRenewalUrlAsync(string refreshToken, string state,
        CancellationToken cancellationToken)
    {
        EnableBankingSessionStatus session = await _enableBankingApiService.GetSessionAsync(refreshToken,
            cancellationToken);

        return await StartAuthorisationAsync(new EnableBankingBankId(session.Aspsp.Country, session.Aspsp.Name),
            state, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<AggregatorConnection>> GetConnectionsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        EnableBankingSessionStatus session = await _enableBankingApiService.GetSessionAsync(accessToken,
            cancellationToken);

        RememberAccounts(accessToken, session.AccountsData);

        EnableBankingBankId bankId = new(session.Aspsp.Country, session.Aspsp.Name);
        EnableBankingBank? bank = await FindBankAsync(bankId, cancellationToken);

        return
        [
            new AggregatorConnection(bankId.ToString(), session.Aspsp.Name, bank?.Logo ?? string.Empty,
                [.. GrantedScopes], session.Access.ValidUntil.UtcDateTime)
        ];
    }

    /// <inheritdoc/>
    /// <remarks>None when the bank has no logo.</remarks>
    public async Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(logoUri))
        {
            return [];
        }

        return await _enableBankingApiService.GetLogoAsync(logoUri, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>Card accounts are left out, cards aren't synced through Enable Banking yet.</remarks>
    public async Task<List<AggregatorAccount>> GetAccountsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> accountUids = await AccountUidsAsync(accessToken, cancellationToken);

        List<AggregatorAccount> accounts = [];

        foreach (string accountUid in accountUids.Values)
        {
            EnableBankingAccount account =
                await _enableBankingApiService.GetAccountDetailsAsync(accountUid, cancellationToken);

            if (account.IsCard)
            {
                continue;
            }

            accounts.Add(account.ToAccount());
        }

        return accounts;
    }

    /// <inheritdoc/>
    /// <remarks>None, cards come back as card accounts, which aren't synced through Enable Banking yet.</remarks>
    public Task<List<AggregatorCard>> GetCardsAsync(BankAuthorisation authorisation, string accessToken,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<AggregatorCard>>([]);

    /// <inheritdoc/>
    public async Task<List<AccountBalance>> GetBalancesAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        string accountUid = await AccountUidAsync(account, accessToken, cancellationToken);

        List<EnableBankingBalance> balances =
            await _enableBankingApiService.GetBalancesAsync(accountUid, cancellationToken);

        AccountBalance? balance = balances.ToAccountBalance(_timeProvider.UtcNow);

        if (balance is null)
        {
            return [];
        }

        return [balance];
    }

    /// <inheritdoc/>
    public async Task<List<TransactionDetails>> GetTransactionsAsync(BankAccount account, string accessToken,
        DateTime? from, CancellationToken cancellationToken)
    {
        string accountUid = await AccountUidAsync(account, accessToken, cancellationToken);

        DateOnly? fromDay = null;

        if (from is not null)
        {
            fromDay = DateOnly.FromDateTime(from.Value);
        }

        List<EnableBankingTransaction> transactions =
            await _enableBankingApiService.GetTransactionsAsync(accountUid, fromDay, cancellationToken);

        // Kept for the pending transactions, read next, so the bank is only asked once
        _pendingByAccountUid[accountUid] = [.. transactions.Where(IsPending)];

        return transactions.Where(IsBooked).ToDetails(isPending: false, Today());
    }

    /// <inheritdoc/>
    public async Task<List<TransactionDetails>> GetPendingTransactionsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        string accountUid = await AccountUidAsync(account, accessToken, cancellationToken);

        if (!_pendingByAccountUid.Remove(accountUid, out List<EnableBankingTransaction>? pending))
        {
            DateOnly from = DateOnly.FromDateTime(_timeProvider.UtcNow - PendingLookBack);

            List<EnableBankingTransaction> transactions =
                await _enableBankingApiService.GetTransactionsAsync(accountUid, from, cancellationToken);

            pending = [.. transactions.Where(IsPending)];
        }

        return pending.ToDetails(isPending: true, Today());
    }

    /// <inheritdoc/>
    /// <remarks>None, Enable Banking doesn't give them.</remarks>
    public Task<List<StandingOrderDetails>> GetStandingOrdersAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<StandingOrderDetails>>([]);

    /// <inheritdoc/>
    /// <remarks>None, Enable Banking doesn't give them.</remarks>
    public Task<List<DirectDebitDetails>> GetDirectDebitsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<DirectDebitDetails>>([]);

    /// <summary>
    /// Starts a consent at <paramref name="bankId"/> lasting as long as the bank allows, giving the link where the
    /// user signs in.
    /// </summary>
    /// <param name="bankId">The bank.</param>
    /// <param name="state">Sent back with the code.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<string> StartAuthorisationAsync(EnableBankingBankId bankId, string state,
        CancellationToken cancellationToken)
    {
        EnableBankingBank? bank = await FindBankAsync(bankId, cancellationToken);

        TimeSpan consentLength = DefaultConsentLength;

        if (bank is { MaximumConsentValidity: > 0 })
        {
            consentLength = TimeSpan.FromSeconds(bank.MaximumConsentValidity) - ConsentLengthMargin;
        }

        EnableBankingAuthorisationRequest request = new()
        {
            Access = new EnableBankingAccess
            {
                ValidUntil = _timeProvider.GetUtcNow() + consentLength,
                Balances = true,
                Transactions = true
            },
            Aspsp = new EnableBankingBankReference { Name = bankId.Name, Country = bankId.Country },
            State = state,
            RedirectUrl = _enableBankingConfiguration.AuthRedirectUrl
                          ?? throw new InvalidOperationException("Enable Banking isn't set up."),
            PsuType = PersonalAccounts
        };

        EnableBankingAuthorisation authorisation =
            await _enableBankingApiService.StartAuthorisationAsync(request, cancellationToken);

        return authorisation.Url;
    }

    /// <summary>
    /// The bank, null when Enable Banking doesn't list it.
    /// </summary>
    /// <param name="bankId">The bank.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<EnableBankingBank?> FindBankAsync(EnableBankingBankId bankId,
        CancellationToken cancellationToken)
    {
        List<EnableBankingBank> banks =
            await _enableBankingApiService.GetBanksAsync(bankId.Country, cancellationToken);

        return banks.FirstOrDefault(x => x.Name == bankId.Name);
    }

    /// <summary>
    /// The account's id in the session.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The account isn't shared in the session.</exception>
    private async Task<string> AccountUidAsync(BankAccount account, string sessionId,
        CancellationToken cancellationToken)
    {
        string identificationHash = account.ExternalIdThrough(Kind)
                                    ?? throw new InvalidOperationException(
                                        $"Account {account.Id} has no id with {Kind}.");

        Dictionary<string, string> accountUids = await AccountUidsAsync(sessionId, cancellationToken);

        if (accountUids.TryGetValue(identificationHash, out string? accountUid))
        {
            return accountUid;
        }

        throw new InvalidOperationException($"Account {account.Id} isn't shared in its {Kind} session.");
    }

    /// <summary>
    /// The session's account ids by their hashes, asked for once.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<string, string>> AccountUidsAsync(string sessionId,
        CancellationToken cancellationToken)
    {
        if (_accountUidsBySession.TryGetValue(sessionId, out Dictionary<string, string>? accountUids))
        {
            return accountUids;
        }

        EnableBankingSessionStatus session =
            await _enableBankingApiService.GetSessionAsync(sessionId, cancellationToken);

        return RememberAccounts(sessionId, session.AccountsData);
    }

    /// <summary>
    /// Keeps the session's account ids, leaving out any that can't be read.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="accounts">Its accounts.</param>
    private Dictionary<string, string> RememberAccounts(string sessionId,
        IEnumerable<EnableBankingSessionAccount> accounts)
    {
        Dictionary<string, string> accountUids = new(StringComparer.Ordinal);

        foreach (EnableBankingSessionAccount account in accounts)
        {
            if (account.Uid is not null)
            {
                accountUids.TryAdd(account.IdentificationHash, account.Uid);
            }
        }

        _accountUidsBySession[sessionId] = accountUids;

        return accountUids;
    }

    /// <summary>
    /// The session's id as both tokens, lasting until the consent ends.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="validUntil">When the consent ends.</param>
    private AggregatorTokens Tokens(string sessionId, DateTimeOffset validUntil)
    {
        double secondsLeft = (validUntil - _timeProvider.GetUtcNow()).TotalSeconds;

        return new AggregatorTokens(sessionId, sessionId, (int)Math.Clamp(secondsLeft, 0, int.MaxValue));
    }

    /// <summary>
    /// The day now, in UTC.
    /// </summary>
    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.UtcNow);

    /// <summary>
    /// Whether a transaction has settled.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static bool IsBooked(EnableBankingTransaction transaction) => transaction.Status == BookedStatus;

    /// <summary>
    /// Whether a transaction hasn't settled yet.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static bool IsPending(EnableBankingTransaction transaction) =>
        PendingStatuses.Contains(transaction.Status);
}
