using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// An open banking service FinTrack reaches banks through, such as TrueLayer. It connects banks and fetches what's
/// synced, giving it back in FinTrack's shapes, so nothing else knows the service's own. A card's amounts come back
/// signed like an account's, money out negative, and what's owed on it as a negative balance.
/// </summary>
public interface IBankAggregator
{
    /// <summary>
    /// Which service it is.
    /// </summary>
    BankAggregator Kind { get; }

    /// <summary>
    /// Whether its settings are filled in. Banks are only offered and synced through it once they are.
    /// </summary>
    bool IsConfigured { get; }

        /// <summary>
    /// Whether the user consents to one bank at a time through it. Otherwise one consent can cover several.
    /// </summary>
    bool ConnectsOneBankAtATime { get; }

    /// <summary>
    /// Whether it gives standing orders and direct debits. When it doesn't, a sync through it leaves the stored ones
    /// alone rather than taking its silence for none.
    /// </summary>
    bool GivesRecurringPayments { get; }

    /// <summary>
    /// The banks that can be connected.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<OpenBankingProvider> GetBanksAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The link that takes the user to connect their bank.
    /// </summary>
    /// <param name="providerIds">The banks to offer.</param>
    /// <param name="scopes">What to ask the user to share.</param>
    /// <param name="state">Sent back with the code, to check it comes from this sign in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">The aggregator can't offer those banks together.</exception>
    Task<string> GetAuthUrlAsync(IEnumerable<string> providerIds, IEnumerable<string> scopes, string state,
        CancellationToken cancellationToken);

    /// <summary>
    /// Exchanges the code a bank gave back, once the user consented, for tokens.
    /// </summary>
    /// <param name="accessCode">The code the bank gave back.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AggregatorTokens> ExchangeCodeAsync(string accessCode, CancellationToken cancellationToken);

    /// <summary>
    /// New tokens from the refresh token.
    /// </summary>
    /// <param name="refreshToken">The connection's latest refresh token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AggregatorTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>
    /// A link that signs the user in to their bank again to renew the consent behind
    /// <paramref name="refreshToken"/>, keeping the same connection. They come back with an access code, as when
    /// connecting.
    /// </summary>
    /// <param name="refreshToken">The connection's latest refresh token.</param>
    /// <param name="state">Sent back with the code where the aggregator allows it, to check it comes from this sign
    /// in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="HttpRequestException">The service refused.</exception>
    Task<string> GetRenewalUrlAsync(string refreshToken, string state, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the consent behind <paramref name="refreshToken"/> at the service, so it stops reading the bank, as the
    /// user has removed it.
    /// </summary>
    /// <param name="refreshToken">The connection's latest refresh token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="HttpRequestException">The service refused or couldn't be reached.</exception>
    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>
    /// The banks the user consented to with these tokens.
    /// </summary>
    /// <param name="accessToken">The new access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AggregatorConnection>> GetConnectionsAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>
    /// A bank's logo.
    /// </summary>
    /// <param name="logoUri">Where the logo is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken);

    /// <summary>
    /// The connection's accounts.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AggregatorAccount>> GetAccountsAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>
    /// The connection's credit and charge cards, none without asking when its consent doesn't cover them.
    /// </summary>
    /// <param name="authorisation">The consent it goes through.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AggregatorCard>> GetCardsAsync(BankAuthorisation authorisation, string accessToken,
        CancellationToken cancellationToken);

    /// <summary>
    /// An account or card's balances, the first being the one used.
    /// </summary>
    /// <param name="account">The account or card.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AccountBalance>> GetBalancesAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken);

    /// <summary>
    /// An account or card's settled transactions.
    /// </summary>
    /// <param name="account">The account or card.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="from">The earliest to get, null for as far back as the bank gives.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<TransactionDetails>> GetTransactionsAsync(BankAccount account, string accessToken, DateTime? from,
        CancellationToken cancellationToken);

    /// <summary>
    /// All of an account or card's pending transactions.
    /// </summary>
    /// <param name="account">The account or card.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<TransactionDetails>> GetPendingTransactionsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken);

    /// <summary>
    /// An account's standing orders. Banks only release them soon after the user authenticates.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<StandingOrderDetails>> GetStandingOrdersAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken);

    /// <summary>
    /// An account's direct debits. Banks only release them soon after the user authenticates.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<DirectDebitDetails>> GetDirectDebitsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken);
}
