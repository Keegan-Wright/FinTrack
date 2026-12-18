using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.Plaid;

/// <summary>
/// Calls Plaid's API, in its own shapes. A refused request throws <see cref="HttpRequestException"/>.
/// </summary>
public interface IPlaidApiService
{
    /// <summary>
    /// Makes a link to Plaid's page, where the user signs in to their bank.
    /// </summary>
    /// <param name="request">Who for, and whether it's for a new bank or one already connected.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlaidLinkToken> CreateLinkTokenAsync(PlaidLinkTokenRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// How the sign ins through a link went.
    /// </summary>
    /// <param name="linkToken">The link's token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlaidLinkTokenDetails> GetLinkTokenAsync(string linkToken, CancellationToken cancellationToken);

    /// <summary>
    /// Turns the public token a sign in gave into the connection's access token.
    /// </summary>
    /// <param name="publicToken">The public token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlaidPublicTokenExchange> ExchangePublicTokenAsync(string publicToken, CancellationToken cancellationToken);

    /// <summary>
    /// The connection, with its bank, when its consent ends and whether it can be read.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlaidItem> GetItemAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the connection, so Plaid stops reading the bank and billing for it.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="HttpRequestException">Plaid refused.</exception>
    Task RemoveItemAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>
    /// A bank, with its logo.
    /// </summary>
    /// <param name="institutionId">Plaid's id for the bank.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlaidInstitution> GetInstitutionAsync(string institutionId, CancellationToken cancellationToken);

    /// <summary>
    /// The connection's accounts with their balances, as Plaid last read them.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<PlaidAccount>> GetAccountsAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>
    /// An account's transactions between two days, settled and pending, every page of them.
    /// </summary>
    /// <param name="accessToken">The connection's access token.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="from">The earliest day.</param>
    /// <param name="to">The latest day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<PlaidTransaction>> GetTransactionsAsync(string accessToken, string accountId, DateOnly from,
        DateOnly to, CancellationToken cancellationToken);
}
