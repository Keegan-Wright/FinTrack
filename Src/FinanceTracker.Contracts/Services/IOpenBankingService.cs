using FinanceTracker.Contracts.OpenBanking;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Connecting the signed in user's banks through the open banking aggregators that are set up, such as TrueLayer.
/// </summary>
/// <remarks>
/// Connecting is a round trip through an aggregator. Pick banks from
/// <see cref="GetOpenBankingProvidersForClientAsync"/>, send the user to <see cref="BuildAuthUrlAsync"/>, then hand the
/// access code they come back with to <see cref="AddVendorViaAccessCodeAsync"/>. Renewing a connection's consent is the
/// same round trip, starting from <see cref="GetRenewalUrlAsync"/> instead. Starting one forgets any earlier one the
/// user hadn't finished.
/// </remarks>
public interface IOpenBankingService
{
    /// <summary>
    /// The banks that can be connected, by display name, through every aggregator that's set up. A choice standing for
    /// any bank comes first. One that can't be reached is left out until it can.
    /// </summary>
    IAsyncEnumerable<OpenBankingProvider> GetOpenBankingProvidersForClientAsync(
        CancellationToken cancellationToken);

    /// <summary>
    /// The aggregator's consent page for the chosen banks and scopes.
    /// </summary>
    /// <exception cref="NotFoundException">The connection to authorise as well isn't the user's.</exception>
    Task<string> BuildAuthUrlAsync(ProviderSetupUrl setupProvider, CancellationToken cancellationToken);

    /// <summary>
    /// Exchanges the access code from the aggregator's consent page for tokens, connects (or reconnects) each bank it
    /// covers, then queues a sync of the user's connections, which runs in the background. The code belongs to the
    /// sign in the user last started.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> once the banks are connected and the sync queued. Never <see langword="false"/>, failures
    /// throw.
    /// </returns>
    /// <exception cref="HttpRequestException">The aggregator rejected the access code, or couldn't be
    /// reached.</exception>
    /// <exception cref="InvalidOperationException">
    /// The state doesn't match the sign in the user started, or there's no sign in to finish.
    /// </exception>
    Task<bool> AddVendorViaAccessCodeAsync(AddVendor addVendor, CancellationToken cancellationToken);

    /// <summary>
    /// The user's connected banks, by name, with when each one's consent ends.
    /// </summary>
    IAsyncEnumerable<BankConnectionSummary> GetConnectionsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// A link that signs the user in to the connection's bank again to renew its consent through
    /// <paramref name="aggregator"/>, keeping the same connection. They come back with an access code for
    /// <see cref="AddVendorViaAccessCodeAsync"/>.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="aggregator">The aggregator whose consent to renew.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">
    /// The connection doesn't exist, the user doesn't own it, or it isn't authorised through that aggregator.
    /// </exception>
    /// <exception cref="HttpRequestException">
    /// The provider refused, e.g. consent ended too long ago, so the bank has to be connected again from scratch.
    /// </exception>
    Task<string> GetRenewalUrlAsync(Guid connectionId, OpenBankingAggregator aggregator,
        CancellationToken cancellationToken);

    /// <summary>
    /// Pauses or resumes a connection's syncs. Paused, it keeps its data but isn't synced and isn't counted as
    /// needing renewal. Resumed, it's synced straight away.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="change">Whether it's paused.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The connection doesn't exist or the user doesn't own it.</exception>
    Task ChangeSyncAsync(Guid connectionId, ChangeConnectionSync change, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a connection and everything that came from it, its accounts, their transactions, balances, bills and
    /// attachments. Each service it goes through is told to stop reading the bank first. One that can't be is named
    /// in the result, the connection is removed all the same.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The connection doesn't exist or the user doesn't own it.</exception>
    Task<BankConnectionRemoved> RemoveConnectionAsync(Guid connectionId, CancellationToken cancellationToken);

#if DEBUG
    /// <summary>
    /// The Debug page's consent states. Moves when a connection's consent through one aggregator ends, so it shows as
    /// ending soon or ended. The user's own connections only. Debug builds only.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="change">The aggregator and when its consent ends now.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">
    /// The connection doesn't exist, the user doesn't own it, or it isn't authorised through that aggregator.
    /// </exception>
    Task MoveTestConsentEndAsync(Guid connectionId, MoveTestConsentEnd change, CancellationToken cancellationToken);
#endif
}
