using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;
using Microsoft.Extensions.Caching.Hybrid;

namespace FinanceTracker.Infrastructure.OpenBanking.Plaid;

/// <summary>
/// Reaches banks through Plaid, mapping its answers into FinTrack's shapes.
/// </summary>
/// <remarks>
/// <para>
/// The user picks their bank on Plaid's own page, so Plaid is offered as one choice rather than a list of banks.
/// Plaid sends them back with no code, only to the address it was given, so that address carries the sign in's state
/// as the code too. The code finds the link the sign in went through, kept here until they're back, and the link
/// gives the token that's exchanged for the connection's access token.
/// </para>
/// <para>
/// The access token doesn't expire and there's no refresh token, so the access token stands in for both, and
/// "refreshing" checks the bank can still be read. Renewing signs in to the same connection again, keeping its
/// access token.
/// </para>
/// <para>
/// Plaid doesn't give standing orders or direct debits. Credit cards come back as credit accounts, synced as cards.
/// The transactions of every status come in one call and the pending ones are kept for when they're asked for.
/// </para>
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBankAggregator>]
public sealed class PlaidAggregator : IBankAggregator
{
    /// <summary>
    /// The id of the one choice Plaid is offered as, its page being where the bank's picked.
    /// </summary>
    public const string AnyBankId = "plaid";

    /// <summary>
    /// FinTrack's name on Plaid's page.
    /// </summary>
    private const string ClientName = "FinTrack";

    /// <summary>
    /// The language of Plaid's page.
    /// </summary>
    private const string Language = "en";

    /// <summary>
    /// Where a sign in is kept until the user's back, by its state.
    /// </summary>
    private const string SignInCacheKey = "open-banking:plaid:sign-in:";

    /// <summary>
    /// What a consent covers. Plaid's always covers the accounts, their balances and transactions.
    /// </summary>
    private static readonly string[] GrantedScopes = ["accounts", "balance", "transactions"];

    /// <summary>
    /// What's read from the bank.
    /// </summary>
    private static readonly string[] Products = ["transactions"];

    /// <summary>
    /// How long the access token is taken to last, so the bank is checked daily.
    /// </summary>
    private static readonly TimeSpan CheckEvery = TimeSpan.FromDays(1);

    /// <summary>
    /// How long a consent lasts when Plaid doesn't say it ends, US banks being asked again about yearly.
    /// </summary>
    private static readonly TimeSpan DefaultConsentLength = TimeSpan.FromDays(365);

    /// <summary>
    /// How far back transactions go when the earliest isn't given, the most Plaid holds, and how much history a new
    /// connection asks Plaid for.
    /// </summary>
    private static readonly TimeSpan LongestLookBack = TimeSpan.FromDays(730);

    /// <summary>
    /// Asks Plaid for as much history as it holds when connecting.
    /// </summary>
    private static readonly PlaidLinkTransactions MostHistory = new()
    {
        DaysRequested = (int)LongestLookBack.TotalDays
    };

    /// <summary>
    /// How far back pending transactions are looked for, when they weren't read with the settled ones.
    /// </summary>
    private static readonly TimeSpan PendingLookBack = TimeSpan.FromDays(30);

    // Long enough to sign in at the bank, as the sign in it belongs to lasts
    private static readonly HybridCacheEntryOptions SignInCacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromHours(1)
    };

    // Reads a sign in without storing anything when there's none
    private static readonly HybridCacheEntryOptions ReadSignInOptions = new()
    {
        Flags = HybridCacheEntryFlags.DisableLocalCacheWrite | HybridCacheEntryFlags.DisableDistributedCacheWrite
    };

    private readonly IPlaidApiService _plaidApiService;
    private readonly PlaidConfiguration _plaidConfiguration;
    private readonly HybridCache _cache;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Each connection's accounts, by its access token, asked for once.
    /// </summary>
    private readonly Dictionary<string, List<PlaidAccount>> _accountsByAccessToken = new(StringComparer.Ordinal);

    /// <summary>
    /// The pending transactions read with an account's settled ones, by the account's id.
    /// </summary>
    private readonly Dictionary<string, List<PlaidTransaction>> _pendingByAccountId = new(StringComparer.Ordinal);

    /// <param name="plaidApiService">Calls Plaid.</param>
    /// <param name="plaidConfiguration">Plaid's settings.</param>
    /// <param name="cache">Keeps sign ins until the user's back.</param>
    /// <param name="timeProvider">The clock.</param>
    public PlaidAggregator(IPlaidApiService plaidApiService, PlaidConfiguration plaidConfiguration, HybridCache cache,
        TimeProvider timeProvider)
    {
        _plaidApiService = plaidApiService;
        _plaidConfiguration = plaidConfiguration;
        _cache = cache;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public BankAggregator Kind => BankAggregator.Plaid;

    /// <inheritdoc/>
    public bool IsConfigured => _plaidConfiguration.IsConfigured;

    /// <inheritdoc/>
    public bool ConnectsOneBankAtATime => true;

    /// <inheritdoc/>
    public bool GivesRecurringPayments => false;

    /// <inheritdoc/>
    /// <remarks>One, standing for any bank, as the user picks theirs on Plaid's page.</remarks>
    public async IAsyncEnumerable<OpenBankingProvider> GetBanksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;

        yield return new OpenBankingProvider
        {
            ProviderId = AnyBankId,
            DisplayName = "Your bank, picked on Plaid's page",
            Country = string.Join(", ", _plaidConfiguration.Countries).ToLowerInvariant(),
            LogoUrl = string.Empty,
            Scopes = GrantedScopes,
            StandsForAnyBank = true
        };
    }

    /// <inheritdoc/>
    /// <remarks>Plaid's page, where the user picks their bank.</remarks>
    public async Task<string> GetAuthUrlAsync(IEnumerable<string> providerIds, IEnumerable<string> scopes,
        string state, CancellationToken cancellationToken)
    {
        List<string> banks = [.. providerIds];

        if (banks is not [AnyBankId])
        {
            throw new ArgumentException("Plaid's bank is picked on its own page.", nameof(providerIds));
        }

        return await StartSignInAsync(null, state, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>The code is the sign in's state, see the class's remarks.</remarks>
    /// <exception cref="HttpRequestException">The sign in has expired, or no bank was connected.</exception>
    /// <exception cref="InvalidOperationException">Signing in again didn't fix the connection.</exception>
    public async Task<AggregatorTokens> ExchangeCodeAsync(string accessCode, CancellationToken cancellationToken)
    {
        string key = SignInCacheKey + accessCode;

        PlaidSignIn signIn = await _cache.GetOrCreateAsync(key,
                                 static _ => ValueTask.FromResult<PlaidSignIn?>(null), ReadSignInOptions,
                                 cancellationToken: cancellationToken)
                             ?? throw new HttpRequestException("The Plaid sign in has expired.");

        string accessToken;

        if (signIn.AccessToken is not null)
        {
            await EnsureReadableAsync(signIn.AccessToken, cancellationToken);
            accessToken = signIn.AccessToken;
        }
        else
        {
            PlaidLinkTokenDetails link = await _plaidApiService.GetLinkTokenAsync(signIn.LinkToken,
                cancellationToken);

            string publicToken = link.LinkSessions
                                     .SelectMany(static x => x.Results?.ItemAddResults ?? [])
                                     .Select(static x => x.PublicToken)
                                     .LastOrDefault()
                                 ?? throw new HttpRequestException("No bank was connected on Plaid's page.");

            PlaidPublicTokenExchange exchange =
                await _plaidApiService.ExchangePublicTokenAsync(publicToken, cancellationToken);

            accessToken = exchange.AccessToken;
        }

        await _cache.RemoveAsync(key, cancellationToken);

        return Tokens(accessToken);
    }

    /// <inheritdoc/>
    /// <remarks>The access token stands in for the refresh token. Plaid stops billing for the bank once it's gone.
    /// </remarks>
    public Task RevokeAsync(string refreshToken, CancellationToken cancellationToken) =>
        _plaidApiService.RemoveItemAsync(refreshToken, cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The bank can't be read until the user signs in again.</exception>
    public async Task<AggregatorTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        await EnsureReadableAsync(refreshToken, cancellationToken);

        return Tokens(refreshToken);
    }

    /// <inheritdoc/>
    /// <remarks>Plaid's page signing in to the same connection again.</remarks>
    public async Task<string> GetRenewalUrlAsync(string refreshToken, string state,
        CancellationToken cancellationToken) =>
        await StartSignInAsync(refreshToken, state, cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">Plaid doesn't say which bank it is.</exception>
    public async Task<List<AggregatorConnection>> GetConnectionsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        PlaidItem item = await _plaidApiService.GetItemAsync(accessToken, cancellationToken);

        string institutionId = item.InstitutionId
                               ?? throw new InvalidOperationException("Plaid didn't say which bank was connected.");

        PlaidInstitution institution = await _plaidApiService.GetInstitutionAsync(institutionId, cancellationToken);

        DateTime consentExpiresAt = item.ConsentExpirationTime?.UtcDateTime
                                    ?? _timeProvider.UtcNow + DefaultConsentLength;

        return
        [
            new AggregatorConnection(institution.InstitutionId, institution.Name, institution.LogoAddress(),
                [.. GrantedScopes], consentExpiresAt)
        ];
    }

    /// <inheritdoc/>
    /// <remarks>Plaid's logos come with the bank, so the address holds the logo itself. None when it's empty.</remarks>
    public Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(logoUri) ||
            !logoUri.StartsWith(PlaidMappings.LogoAddressPrefix, StringComparison.Ordinal))
        {
            return Task.FromResult<byte[]>([]);
        }

        try
        {
            return Task.FromResult(Convert.FromBase64String(logoUri[PlaidMappings.LogoAddressPrefix.Length..]));
        }
        catch (FormatException)
        {
            return Task.FromResult<byte[]>([]);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Credit accounts are left out, they come back as cards.</remarks>
    public async Task<List<AggregatorAccount>> GetAccountsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        List<PlaidAccount> accounts = await AccountsAsync(accessToken, cancellationToken);

        return [.. accounts.Where(static x => !x.IsCard).Select(static x => x.ToAccount())];
    }

    /// <inheritdoc/>
    /// <remarks>The connection's credit accounts.</remarks>
    public async Task<List<AggregatorCard>> GetCardsAsync(BankAuthorisation authorisation, string accessToken,
        CancellationToken cancellationToken)
    {
        List<PlaidAccount> accounts = await AccountsAsync(accessToken, cancellationToken);

        return [.. accounts.Where(static x => x.IsCard).Select(static x => x.ToCard())];
    }

    /// <inheritdoc/>
    /// <remarks>The balances Plaid last read, which cost nothing to ask for.</remarks>
    public async Task<List<AccountBalance>> GetBalancesAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        PlaidAccount plaidAccount = await AccountAsync(account, accessToken, cancellationToken);

        AccountBalance? balance = plaidAccount.ToBalance(_timeProvider.UtcNow);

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
        PlaidAccount plaidAccount = await AccountAsync(account, accessToken, cancellationToken);

        DateOnly fromDay = DateOnly.FromDateTime(from ?? _timeProvider.UtcNow - LongestLookBack);

        List<PlaidTransaction> transactions = await _plaidApiService.GetTransactionsAsync(accessToken,
            plaidAccount.AccountId, fromDay, Today(), cancellationToken);

        // Kept for the pending transactions, read next, so Plaid is only asked once
        _pendingByAccountId[plaidAccount.AccountId] = [.. transactions.Where(static x => x.Pending)];

        return transactions.Where(static x => !x.Pending).ToDetails(plaidAccount.Currency);
    }

    /// <inheritdoc/>
    public async Task<List<TransactionDetails>> GetPendingTransactionsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        PlaidAccount plaidAccount = await AccountAsync(account, accessToken, cancellationToken);

        if (!_pendingByAccountId.Remove(plaidAccount.AccountId, out List<PlaidTransaction>? pending))
        {
            DateOnly from = DateOnly.FromDateTime(_timeProvider.UtcNow - PendingLookBack);

            List<PlaidTransaction> transactions = await _plaidApiService.GetTransactionsAsync(accessToken,
                plaidAccount.AccountId, from, Today(), cancellationToken);

            pending = [.. transactions.Where(static x => x.Pending)];
        }

        return pending.ToDetails(plaidAccount.Currency);
    }

    /// <inheritdoc/>
    /// <remarks>None, Plaid doesn't give them.</remarks>
    public Task<List<StandingOrderDetails>> GetStandingOrdersAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<StandingOrderDetails>>([]);

    /// <inheritdoc/>
    /// <remarks>None, Plaid doesn't give them.</remarks>
    public Task<List<DirectDebitDetails>> GetDirectDebitsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<DirectDebitDetails>>([]);

    /// <summary>
    /// Makes a link to Plaid's page and keeps it until the user's back, giving the page's address.
    /// </summary>
    /// <param name="accessToken">The connection to sign in to again, null for a new one.</param>
    /// <param name="state">The sign in's state, which comes back as the code too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">Plaid isn't set up, or gave no page.</exception>
    private async Task<string> StartSignInAsync(string? accessToken, string state,
        CancellationToken cancellationToken)
    {
        Uri redirectUrl = _plaidConfiguration.AuthRedirectUrl
                          ?? throw new InvalidOperationException("Plaid isn't set up.");

        PlaidLinkTokenRequest request = new()
        {
            ClientName = ClientName,
            Language = Language,
            CountryCodes = _plaidConfiguration.Countries,
            // Not personal, the sign in's state stands in for the user
            User = new PlaidLinkUser { ClientUserId = state },
            Products = accessToken is null ? Products : null,
            Transactions = accessToken is null ? MostHistory : null,
            AccessToken = accessToken,
            HostedLink = new PlaidHostedLink { CompletionRedirectUri = CompletionAddress(redirectUrl, state) }
        };

        PlaidLinkToken link = await _plaidApiService.CreateLinkTokenAsync(request, cancellationToken);

        string hostedLinkUrl = link.HostedLinkUrl
                               ?? throw new InvalidOperationException("Plaid gave no page to sign in on.");

        await _cache.SetAsync(SignInCacheKey + state, new PlaidSignIn(link.LinkToken, accessToken),
            SignInCacheOptions, cancellationToken: cancellationToken);

        return hostedLinkUrl;
    }

    /// <summary>
    /// Where Plaid sends the user back to, carrying the state as both the code and the state.
    /// </summary>
    /// <param name="redirectUrl">The redirect address.</param>
    /// <param name="state">The sign in's state.</param>
    private static string CompletionAddress(Uri redirectUrl, string state)
    {
        string escaped = Uri.EscapeDataString(state);
        string separator = string.IsNullOrEmpty(redirectUrl.Query) ? "?" : "&";

        return $"{redirectUrl}{separator}code={escaped}&state={escaped}";
    }

    /// <summary>
    /// Throws when Plaid can't read the bank, as when the user has to sign in again.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">It can't be read.</exception>
    private async Task EnsureReadableAsync(string accessToken, CancellationToken cancellationToken)
    {
        PlaidItem item = await _plaidApiService.GetItemAsync(accessToken, cancellationToken);

        if (item.Error is not null)
        {
            throw new InvalidOperationException(
                $"Plaid can't read the bank, {item.Error.ErrorCode}. It has to be signed in to again.");
        }
    }

    /// <summary>
    /// The connection's accounts, asked for once.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PlaidAccount>> AccountsAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (_accountsByAccessToken.TryGetValue(accessToken, out List<PlaidAccount>? accounts))
        {
            return accounts;
        }

        accounts = await _plaidApiService.GetAccountsAsync(accessToken, cancellationToken);
        _accountsByAccessToken[accessToken] = accounts;

        return accounts;
    }

    /// <summary>
    /// The account as Plaid has it.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The connection doesn't share it.</exception>
    private async Task<PlaidAccount> AccountAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        string accountId = account.ExternalIdThrough(Kind)
                           ?? throw new InvalidOperationException($"Account {account.Id} has no id with {Kind}.");

        List<PlaidAccount> accounts = await AccountsAsync(accessToken, cancellationToken);

        return accounts.FirstOrDefault(x => x.AccountId == accountId)
               ?? throw new InvalidOperationException($"Account {account.Id} isn't shared through {Kind}.");
    }

    /// <summary>
    /// The access token as both tokens, checked again after a day.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    private static AggregatorTokens Tokens(string accessToken) =>
        new(accessToken, accessToken, (int)CheckEvery.TotalSeconds);

    /// <summary>
    /// The day now, in UTC.
    /// </summary>
    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.UtcNow);
}
