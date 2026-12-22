using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <inheritdoc cref="IOpenBankingService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IOpenBankingService>]
public partial class OpenBankingService : ServiceBase<OpenBankingService>, IOpenBankingService
{
    /// <summary>
    /// How long consent lasts.
    /// </summary>
    private static readonly TimeSpan DefaultConsentLifetime = TimeSpan.FromDays(90);

    /// <summary>
    /// The start of the cache key for the banks an aggregator offers, followed by the aggregator.
    /// </summary>
    private const string ProvidersCacheKey = "open-banking:providers:";

    /// <summary>
    /// The start of the cache key for the sign in a user has started, followed by the user's id.
    /// </summary>
    private const string SignInCacheKey = "open-banking:sign-in:";

    // The same for every user and rarely changes, so each aggregator is asked at most every few hours
    private static readonly HybridCacheEntryOptions ProvidersCacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(6),
        LocalCacheExpiration = TimeSpan.FromHours(6)
    };

    // Long enough to sign in at the bank, short enough that a forgotten one doesn't linger
    private static readonly HybridCacheEntryOptions SignInCacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromHours(1)
    };

    // Reads the sign in without storing anything when there's none
    private static readonly HybridCacheEntryOptions ReadSignInOptions = new()
    {
        Flags = HybridCacheEntryFlags.DisableLocalCacheWrite | HybridCacheEntryFlags.DisableDistributedCacheWrite
    };

    private readonly TimeProvider _timeProvider;
    private readonly IBankAggregators _bankAggregators;
    private readonly HybridCache _cache;
    private readonly IOpenBankingSyncScheduler _openBankingSyncScheduler;
    private readonly IDocumentFileStore _documentFileStore;
    private readonly ITransferMatchingService _transferMatchingService;
    private readonly IBillSyncService _billSyncService;
    private readonly IPaySyncService _paySyncService;
    private readonly IPaydayAllocationSyncService _paydayAllocationSyncService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="bankAggregators">Finds the service each connection goes through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="cache">Caches the banks each aggregator offers, and the sign in each user has started.</param>
    /// <param name="openBankingSyncScheduler">Queues syncs.</param>
    /// <param name="documentFileStore">Deletes a removed bank's document files.</param>
    /// <param name="transferMatchingService">Matches a removed bank's transfers' other halves again.</param>
    /// <param name="billSyncService">Refreshes bills once a bank's removed.</param>
    /// <param name="paySyncService">Finds pay again once a bank's removed.</param>
    /// <param name="paydayAllocationSyncService">Refreshes the payday allocation once a bank's removed.</param>
    public OpenBankingService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBankAggregators bankAggregators, ILogger<OpenBankingService> logger,
        TimeProvider timeProvider, HybridCache cache, IOpenBankingSyncScheduler openBankingSyncScheduler,
        IDocumentFileStore documentFileStore, ITransferMatchingService transferMatchingService,
        IBillSyncService billSyncService, IPaySyncService paySyncService,
        IPaydayAllocationSyncService paydayAllocationSyncService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _bankAggregators = bankAggregators;
        _timeProvider = timeProvider;
        _cache = cache;
        _openBankingSyncScheduler = openBankingSyncScheduler;
        _documentFileStore = documentFileStore;
        _transferMatchingService = transferMatchingService;
        _billSyncService = billSyncService;
        _paySyncService = paySyncService;
        _paydayAllocationSyncService = paydayAllocationSyncService;
    }

    /// <summary>
    /// The cache key for the signed in user's sign in.
    /// </summary>
    private string SignInKey => $"{SignInCacheKey}{UserId}";

    /// <inheritdoc/>
    public async IAsyncEnumerable<OpenBankingProvider> GetOpenBankingProvidersForClientAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        List<OpenBankingProvider> providers = [];
        List<HttpRequestException> failures = [];

        foreach (BankAggregator kind in _bankAggregators.Configured)
        {
            try
            {
                providers.AddRange(await _cache.GetOrCreateAsync($"{ProvidersCacheKey}{kind}",
                    token => LoadProvidersAsync(kind, token), ProvidersCacheOptions,
                    cancellationToken: cancellationToken));
            }
            catch (HttpRequestException ex)
            {
                // A failure isn't cached, so the next visit asks that aggregator again
                Logger.LogAggregatorBanksUnavailable(ex, kind);
                failures.Add(ex);
            }
        }

        if (failures.Count > 0 && failures.Count == _bankAggregators.Configured.Count)
        {
            throw new HttpRequestException("No open banking service could be reached.", failures[0]);
        }

        foreach (OpenBankingProvider provider in providers.OrderByDescending(static x => x.StandsForAnyBank)

                     .ThenBy(static x => x.DisplayName)
                     .ThenBy(static x => x.Aggregator))
        {
            yield return provider;
        }
    }

    /// <summary>
    /// Loads the banks an aggregator offers, with their logos, each marked with the aggregator.
    /// </summary>
    /// <param name="kind">The aggregator.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async ValueTask<List<OpenBankingProvider>> LoadProvidersAsync(BankAggregator kind,
        CancellationToken cancellationToken)
    {
        IBankAggregator aggregator = _bankAggregators.For(kind);

        return await aggregator.GetBanksAsync(cancellationToken)
            .Select(x => x with
            {
                Aggregator = kind.ToContract(),
                ConnectsOnItsOwn = aggregator.ConnectsOneBankAtATime
            })
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<string> BuildAuthUrlAsync(ProviderSetupUrl setupProvider, CancellationToken cancellationToken)
    {
        if (setupProvider.ConnectionId is { } connectionId)
        {
            await EnsureConnectionIsTheirsAsync(connectionId, cancellationToken);
        }

        IBankAggregator aggregator = _bankAggregators.For(setupProvider.Aggregator.ToDomain());
        string state = NewState();

        string url = await aggregator.GetAuthUrlAsync(setupProvider.ProviderIds, setupProvider.Scopes, state,
            cancellationToken);

        await RememberSignInAsync(new PendingBankSignIn(state, aggregator.Kind, setupProvider.ConnectionId),
            cancellationToken);

        return url;
    }

    /// <inheritdoc/>
    public async Task<bool> AddVendorViaAccessCodeAsync(AddVendor addVendor, CancellationToken cancellationToken)
    {
        PendingBankSignIn signIn = await SignInToFinishAsync(addVendor.State, cancellationToken);
        IBankAggregator aggregator = _bankAggregators.For(signIn.Aggregator);

        AggregatorTokens providerAccessToken = await aggregator.ExchangeCodeAsync(addVendor.AccessCode,
            cancellationToken);

        List<AggregatorConnection> externalConnections =
            await aggregator.GetConnectionsAsync(providerAccessToken.AccessToken, cancellationToken);

        if (signIn.ConnectionId is not null && externalConnections.Count != 1)
        {
            throw new DomainRuleException("Choose only the one bank when renewing it or adding to it.");
        }

        // What happened to each, logged once saved
        List<(Guid Id, string Action)> connected = [];

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            foreach (AggregatorConnection externalConnection in externalConnections)
            {
                List<string> scopes = externalConnection.Scopes;

                BankConnection? connection = await ConnectionToAuthoriseAsync(context, signIn,
                    externalConnection, cancellationToken);

                DateTime consentExpiresAt = ConsentExpiresAt(externalConnection);

                if (connection is null)
                {
                    connection = new BankConnection(UserId, externalConnection.ProviderId,
                        externalConnection.DisplayName, addVendor.AccessCode, scopes,
                        await aggregator.GetLogoAsync(externalConnection.LogoUri, cancellationToken),
                        _timeProvider.UtcNow, consentExpiresAt, aggregator.Kind);

                    context.BankConnections.Add(connection);
                    connected.Add((connection.Id, "connected"));
                }
                else
                {
                    // Adding a bank that is already connected re-authenticates it, as does renewing it, and adding it
                    // through another aggregator authorises it there too
                    connection.Authorise(aggregator.Kind, externalConnection.ProviderId, addVendor.AccessCode,
                        scopes, _timeProvider.UtcNow, consentExpiresAt);

                    connected.Add((connection.Id, "reconnected"));
                }

                connection.AuthorisationThrough(aggregator.Kind)!.IssueToken(providerAccessToken.AccessToken,
                    providerAccessToken.RefreshToken, _timeProvider.UtcNow, providerAccessToken.ExpiresInSeconds);
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        await _cache.RemoveAsync(SignInKey, cancellationToken);

        foreach ((Guid id, string action) in connected)
        {
            Logger.LogChanged(UserId, action, "bank connection", id);
        }

        // Synced by the background job like any other sync, so transfers are matched and the user is told when it's
        // done
        await _openBankingSyncScheduler.ScheduleUserSyncAsync(UserId, cancellationToken);

        return true;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<BankConnectionSummary> GetConnectionsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Names are encrypted, so they're sorted in memory
        List<BankConnection> connections = await context.BankConnections.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, DateTime> recurringPaymentsUpdatedAt =
            await RecurringPaymentsUpdatedAtAsync(context, connections, cancellationToken);

        DateTime now = _timeProvider.UtcNow;

        foreach (BankConnection connection in connections.OrderBy(static x => x.Name))
        {
            yield return new BankConnectionSummary
            {
                ConnectionId = connection.Id,
                Name = connection.Name,
                Logo = connection.Logo,
                ConsentExpiresAt = connection.ConsentExpiresAt,
                ConsentState = ConsentStateOf(connection.HasConsentLapsed(now), connection.NeedsRenewal(now)),
                SyncPaused = connection.SyncPaused,
                RecurringPaymentsUpdatedAt = GivesRecurringPayments(connection)
                    ? UpdatedAtOrNull(recurringPaymentsUpdatedAt, connection.Id)
                    : null,
                Authorisations = AuthorisationsOf(connection, now),
                CanAlsoConnectThrough = _bankAggregators.Configured
                    .Where(x => connection.AuthorisationThrough(x) is null)
                    .Select(static x => x.ToContract())
                    .ToList()
            };
        }
    }

    /// <summary>
    /// Whether any aggregator the connection is authorised through gives standing orders and direct debits, so it
    /// has them to show.
    /// </summary>
    /// <param name="connection">The connection.</param>
    private bool GivesRecurringPayments(BankConnection connection) =>
        connection.Authorisations.Any(x => _bankAggregators.Configured.Contains(x.Aggregator) &&
                                           _bankAggregators.For(x.Aggregator).GivesRecurringPayments);

    /// <summary>
    /// A connection's consent through each aggregator, the one it syncs through first.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <param name="now">The time now, in UTC.</param>
    private static List<BankAuthorisationSummary> AuthorisationsOf(BankConnection connection, DateTime now) =>
        connection.Authorisations
            .OrderByDescending(x => x.Aggregator == connection.SyncsThrough)
            .ThenBy(static x => x.Aggregator)
            .Select(x => new BankAuthorisationSummary
            {
                Aggregator = x.Aggregator.ToContract(),
                ConsentExpiresAt = x.ConsentExpiresAt,
                ConsentState = ConsentStateOf(x.HasConsentLapsed(now), x.NeedsRenewal(now)),
                Syncing = x.Aggregator == connection.SyncsThrough
            })
            .ToList();

    // A connection missing from the dictionary has never had them, which is null rather than DateTime's default
    /// <summary>
    /// When a connection's standing orders and direct debits last updated, null when never.
    /// </summary>
    /// <param name="updatedAt">When each connection's last updated.</param>
    /// <param name="connectionId">The connection.</param>
    private static DateTime? UpdatedAtOrNull(Dictionary<Guid, DateTime> updatedAt, Guid connectionId)
    {
        if (updatedAt.TryGetValue(connectionId, out DateTime at))
        {
            return at;
        }

        return null;
    }

    /// <summary>
    /// When each of <paramref name="connections"/> last had its standing orders or direct debits fetched, from the
    /// entries a sync leaves only when it saved them. Connections that never have are left out.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="connections">The connections.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, DateTime>> RecurringPaymentsUpdatedAtAsync(
        FinanceTrackerContext context, List<BankConnection> connections, CancellationToken cancellationToken)
    {
        List<Guid> connectionIds = connections.Select(static x => x.Id).ToList();

        return await context.SyncLog
            .Where(static x => x.Type == SyncType.StandingOrders || x.Type == SyncType.DirectDebits)
            .Join(context.BankAccounts, static x => x.AccountId, static x => x.Id,
                static (entry, account) => new { account.ConnectionId, entry.OccurredAt })
            .Where(x => connectionIds.Contains(x.ConnectionId))
            .GroupBy(static x => x.ConnectionId)
            .Select(static x => new { ConnectionId = x.Key, UpdatedAt = x.Max(e => e.OccurredAt) })
            .ToDictionaryAsync(static x => x.ConnectionId, static x => x.UpdatedAt, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<string> GetRenewalUrlAsync(Guid connectionId, OpenBankingAggregator aggregator,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Only the latest token, revoked or not, renewing works for a while after consent has lapsed
        BankConnection connection = await context.BankConnections.OwnedBy(UserId)
            .AsNoTracking()
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens.OrderByDescending(t => t.IssuedAt).Take(1))
            .SingleOrNotFoundAsync(x => x.Id == connectionId, "connection", cancellationToken);

        BankAggregator kind = aggregator.ToDomain();

        BankAuthorisation authorisation = connection.AuthorisationThrough(kind)
                                          ?? throw new NotFoundException(
                                              $"No authorisation through {kind} the user can see was found.");

        string state = NewState();

        string url = await _bankAggregators.For(kind)
            .GetRenewalUrlAsync(authorisation.RefreshTokenForRenewal(), state, cancellationToken);

        await RememberSignInAsync(new PendingBankSignIn(state, kind, connection.Id), cancellationToken);

        return url;
    }

    /// <inheritdoc/>
    public async Task ChangeSyncAsync(Guid connectionId, ChangeConnectionSync change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            BankConnection connection = await context.BankConnections.OwnedBy(UserId)
                .SingleOrNotFoundAsync(x => x.Id == connectionId, "connection", cancellationToken);

            if (change.Paused)
            {
                connection.PauseSync();
            }
            else
            {
                connection.ResumeSync();
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        Logger.LogConnectionSyncChanged(UserId, change.Paused ? "paused" : "resumed", connectionId);

        if (!change.Paused)
        {
            await _openBankingSyncScheduler.ScheduleUserSyncAsync(UserId, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public async Task<BankConnectionRemoved> RemoveConnectionAsync(Guid connectionId,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // The latest token of each, revoked or not, as a lapsed consent may still be live at the service
        BankConnection connection = await context.BankConnections.OwnedBy(UserId)
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens.OrderByDescending(t => t.IssuedAt).Take(1))
            .SingleOrNotFoundAsync(x => x.Id == connectionId, "connection", cancellationToken);

        List<OpenBankingAggregator> notStopped = await RevokeEachAsync(connection, cancellationToken);

        RemovedBankData removed = await BankConnectionRemoval.RemoveAsync(context, connection, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // Their files only once the rows are gone, so a failed save leaves nothing pointing at a missing file
        foreach (Guid documentId in removed.DocumentIds)
        {
            _documentFileStore.Delete(documentId);
        }

        Logger.LogConnectionRemoved(connectionId, UserId, removed.AccountCount, removed.TransactionCount,
            removed.DocumentIds.Count);

        await FollowUpRemovalAsync(removed.Partners, cancellationToken);

        return new BankConnectionRemoved { NotStopped = notStopped };
    }

    /// <summary>
    /// Tells each service the connection goes through to stop reading the bank.
    /// </summary>
    /// <param name="connection">The connection, with each authorisation's latest token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The services that couldn't be told, or aren't set up any more.</returns>
    private async Task<List<OpenBankingAggregator>> RevokeEachAsync(BankConnection connection,
        CancellationToken cancellationToken)
    {
        List<OpenBankingAggregator> notStopped = [];

        foreach (BankAuthorisation authorisation in connection.Authorisations)
        {
            if (!await TryRevokeAsync(connection, authorisation, cancellationToken))
            {
                notStopped.Add(authorisation.Aggregator.ToContract());
            }
        }

        return notStopped;
    }

    /// <summary>
    /// Tells the service behind <paramref name="authorisation"/> to stop reading the bank.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <param name="authorisation">The authorisation, with its latest token.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether it was told.</returns>
    private async Task<bool> TryRevokeAsync(BankConnection connection, BankAuthorisation authorisation,
        CancellationToken cancellationToken)
    {
        if (!_bankAggregators.Configured.Contains(authorisation.Aggregator))
        {
            return false;
        }

        try
        {
            await _bankAggregators.For(authorisation.Aggregator)
                .RevokeAsync(authorisation.RefreshTokenForRenewal(), cancellationToken);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.LogConnectionRevokeFailed(ex, authorisation.Aggregator.ToString(), connection.Id, UserId);

            return false;
        }
    }

    /// <summary>
    /// Brings transfers, bills, pay and the payday allocation up to date without the removed bank. A step that fails
    /// is logged, the next sync runs it again.
    /// </summary>
    /// <param name="partners">The other halves of the removed bank's transfers.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task FollowUpRemovalAsync(IReadOnlyList<Guid> partners, CancellationToken cancellationToken)
    {
        if (partners.Count > 0)
        {
            await RunRemovalStepAsync("Match transfers again",
                () => _transferMatchingService.MatchAroundAsync(partners, cancellationToken), cancellationToken);
        }

        await RunRemovalStepAsync("Sync bills", () => _billSyncService.SyncAsync(cancellationToken),
            cancellationToken);

        await RunRemovalStepAsync("Sync pay", () => _paySyncService.SyncAsync(cancellationToken), cancellationToken);

        await RunRemovalStepAsync("Refresh payday allocation",
            () => _paydayAllocationSyncService.RefreshAsync(cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Runs one step after a removal, logging it when it fails rather than throwing.
    /// </summary>
    /// <param name="step">The step, e.g. Sync bills.</param>
    /// <param name="run">What it runs.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RunRemovalStepAsync(string step, Func<Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await run();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogConnectionRemovalStepFailed(ex, step, UserId);
        }
    }

    /// <summary>
    /// The user's connection to the bank <paramref name="aggregator"/> knows as <paramref name="providerId"/>, with
    /// its authorisations and their active tokens. Null when they haven't connected it through that aggregator.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="aggregator">The aggregator.</param>
    /// <param name="providerId">The aggregator's id for the bank.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<BankConnection?> AuthorisedConnectionAsync(FinanceTrackerContext context,
        BankAggregator aggregator, string providerId, CancellationToken cancellationToken)
    {
        // The bank's id is encrypted, so it's matched by its blind index on the same authorisation as the aggregator
        return await context.BankConnections.OwnedBy(UserId)
            .WhereAnyEncryptedEquals(x => x.Authorisations, x => x.ExternalProviderId, providerId, context,
                x => x.Aggregator == aggregator)
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens.Where(t => t.RevokedAt == null))
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Whether a consent has ended, ends soon or is fine.
    /// </summary>
    /// <param name="lapsed">Whether it has ended.</param>
    /// <param name="needsRenewal">Whether it ends soon, or has.</param>
    private static ConsentState ConsentStateOf(bool lapsed, bool needsRenewal)
    {
        if (lapsed)
        {
            return ConsentState.Lapsed;
        }

        if (needsRenewal)
        {
            return ConsentState.RenewSoon;
        }

        return ConsentState.Active;
    }

    /// <summary>
    /// When the provider says the consent ends, or the usual lifetime from now if it doesn't say.
    /// </summary>
    /// <param name="externalConnection">The connection as the aggregator reports it.</param>
    private DateTime ConsentExpiresAt(AggregatorConnection externalConnection)
    {
        DateTime reported = externalConnection.ConsentExpiresAt;

        if (reported > _timeProvider.UtcNow)
        {
            return reported;
        }

        return _timeProvider.UtcNow + DefaultConsentLifetime;
    }

    /// <summary>
    /// The connection to authorise for a bank the user consented to. The one being renewed or added to when the sign
    /// in was for one, otherwise the user's connection to the bank through that aggregator, null when they have none.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="signIn">The sign in being finished.</param>
    /// <param name="externalConnection">The bank as the aggregator reports it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">The bank is connected through that aggregator as another bank.</exception>
    private async Task<BankConnection?> ConnectionToAuthoriseAsync(FinanceTrackerContext context,
        PendingBankSignIn signIn, AggregatorConnection externalConnection, CancellationToken cancellationToken)
    {
        BankConnection? authorised = await AuthorisedConnectionAsync(context, signIn.Aggregator,
            externalConnection.ProviderId, cancellationToken);

        if (signIn.ConnectionId is not { } connectionId)
        {
            return authorised;
        }

        if (authorised is not null && authorised.Id != connectionId)
        {
            throw new DomainRuleException(
                $"{externalConnection.DisplayName} is already connected as {authorised.Name}, renew it there instead.");
        }

        return await context.BankConnections.OwnedBy(UserId)
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens.Where(t => t.RevokedAt == null))
            .SingleOrNotFoundAsync(x => x.Id == connectionId, "connection", cancellationToken);
    }

    /// <summary>
    /// Checks the user owns the connection.
    /// </summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">They don't, or it doesn't exist.</exception>
    private async Task EnsureConnectionIsTheirsAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        bool theirs = await context.BankConnections.OwnedBy(UserId)
            .AnyAsync(x => x.Id == connectionId, cancellationToken);

        if (!theirs)
        {
            throw new NotFoundException("No connection the user can see or change was found.");
        }
    }

    /// <summary>
    /// A new random state for a sign in.
    /// </summary>
    private static string NewState() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// Keeps the sign in the user has just started, in place of any earlier one.
    /// </summary>
    /// <param name="signIn">The sign in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RememberSignInAsync(PendingBankSignIn signIn, CancellationToken cancellationToken) =>
        await _cache.SetAsync(SignInKey, signIn, SignInCacheOptions, cancellationToken: cancellationToken);

    /// <summary>
    /// The sign in a code finishes. With a state it has to be the one the user started. Without one, as when they
    /// pasted the code in, it's the one they started, or the only aggregator set up when there's none to go on.
    /// </summary>
    /// <param name="state">The state that came back with the code, null when pasted in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">It doesn't match, or there's nothing to go on.</exception>
    private async Task<PendingBankSignIn> SignInToFinishAsync(string? state, CancellationToken cancellationToken)
    {
        PendingBankSignIn? signIn = await _cache.GetOrCreateAsync(SignInKey,
            static _ => ValueTask.FromResult<PendingBankSignIn?>(null), ReadSignInOptions,
            cancellationToken: cancellationToken);

        if (state is not null)
        {
            if (signIn is null || !string.Equals(signIn.State, state, StringComparison.Ordinal))
            {
                throw new DomainRuleException(
                    "That sign in wasn't started here, or has expired. Start connecting again.");
            }

            return signIn;
        }

        if (signIn is not null)
        {
            return signIn;
        }

        if (_bankAggregators.Configured.Count == 1)
        {
            return new PendingBankSignIn(string.Empty, _bankAggregators.Configured[0], null);
        }

        throw new DomainRuleException("That sign in has expired. Start connecting again.");
    }
}
