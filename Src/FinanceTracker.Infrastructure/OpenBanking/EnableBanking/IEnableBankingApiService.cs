using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <summary>
/// Calls Enable Banking's API, in its own shapes. A refused request throws <see cref="HttpRequestException"/>.
/// </summary>
public interface IEnableBankingApiService
{
    /// <summary>
    /// The banks personal accounts can be read from.
    /// </summary>
    /// <param name="country">Only banks in this country, an ISO 3166-1 alpha-2 code, or null for every country.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<EnableBankingBank>> GetBanksAsync(string? country, CancellationToken cancellationToken);

    /// <summary>
    /// Starts a consent, giving the link where the user signs in to their bank.
    /// </summary>
    /// <param name="request">The bank and what to ask for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EnableBankingAuthorisation> StartAuthorisationAsync(EnableBankingAuthorisationRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Turns the code the bank gave back into a session.
    /// </summary>
    /// <param name="code">The code the bank gave back.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EnableBankingSession> AuthoriseSessionAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// A session as it stands.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EnableBankingSessionStatus> GetSessionAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>
    /// An account's details.
    /// </summary>
    /// <param name="accountUid">The account's id in its session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EnableBankingAccount> GetAccountDetailsAsync(string accountUid, CancellationToken cancellationToken);

    /// <summary>
    /// An account's balances.
    /// </summary>
    /// <param name="accountUid">The account's id in its session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<EnableBankingBalance>> GetBalancesAsync(string accountUid, CancellationToken cancellationToken);

    /// <summary>
    /// An account's transactions of every status, every page of them.
    /// </summary>
    /// <param name="accountUid">The account's id in its session.</param>
    /// <param name="from">The earliest day to get, null for as far back as the bank gives.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<EnableBankingTransaction>> GetTransactionsAsync(string accountUid, DateOnly? from,
        CancellationToken cancellationToken);

    /// <summary>
    /// A bank's logo.
    /// </summary>
    /// <param name="logoUri">Where the logo is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken);

    /// <summary>
    /// Ends a session, so Enable Banking stops reading the bank.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="HttpRequestException">Enable Banking refused.</exception>
    Task DeleteSessionAsync(string sessionId, CancellationToken cancellationToken);
}
