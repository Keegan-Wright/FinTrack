using System.Diagnostics;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Revokes the tokens of consents that have lapsed, then tells each owner whose consent ends within a week, or has
/// ended, see <see cref="IConsentNotices"/>.
/// </summary>
public class MonitorOpenBankingTokenExpirationAsync : IJob
{
    private readonly IDbContextFactory<FinanceTrackerContext> _dbContextFactory;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MonitorOpenBankingTokenExpirationAsync> _logger;
    private readonly FinTrackMetrics _metrics;

    /// <param name="dbContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="serviceScopeFactory">Makes the scopes its services run in.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="metrics">Records its metrics.</param>
    public MonitorOpenBankingTokenExpirationAsync(IDbContextFactory<FinanceTrackerContext> dbContextFactory,
        IServiceScopeFactory serviceScopeFactory, TimeProvider timeProvider,
        ILogger<MonitorOpenBankingTokenExpirationAsync> logger, FinTrackMetrics metrics)
    {
        _metrics = metrics;
        _logger = logger;
        _dbContextFactory = dbContextFactory;
        _serviceScopeFactory = serviceScopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        using Activity? performingMonitoringActivity =
            FinTrackActivitySources.App.StartActivity(nameof(MonitorOpenBankingTokenExpirationAsync));

        await RevokeLapsedConnectionsAsync(performingMonitoringActivity, cancellationToken);
        await NotifyOwnersAsync(performingMonitoringActivity, cancellationToken);

        // Consent may have lapsed since the last sync, so the states are counted again
        await using (FinanceTrackerContext dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            await ConnectionHealthReport.RecordAsync(dbContext, _metrics, _timeProvider.UtcNow, cancellationToken);
        }

        performingMonitoringActivity?.AddEvent(new ActivityEvent("Monitor OpenBanking Token Expiration completed"));
    }

    /// <summary>
    /// Revokes the active token of each authorisation whose consent has ended.
    /// </summary>
    /// <param name="activity">The job's span, noting each connection.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RevokeLapsedConnectionsAsync(Activity? activity, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        DateTime now = _timeProvider.UtcNow;
        List<BankConnection> lapsedConnections = await dbContext.BankConnections
            .Where(x => x.Authorisations.Any(a =>
                a.ConsentExpiresAt <= now && a.AccessTokens.Any(t => t.RevokedAt == null)))
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens.Where(t => t.RevokedAt == null))
            .ToListAsync(cancellationToken);

        foreach (BankConnection connection in lapsedConnections)
        {
            activity?.AddEvent(new ActivityEvent(
                $"Consent lapsed for connection {connection.Id} of user {connection.UserId}"));
            connection.RevokeLapsed(now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Raises each owner's consent notices as that owner. One owner failing doesn't stop the rest, it's recorded on
    /// <paramref name="activity"/>.
    /// </summary>
    /// <param name="activity">The job's span, where a failure is recorded.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyOwnersAsync(Activity? activity, CancellationToken cancellationToken)
    {
        List<Guid> owners;
        await using (FinanceTrackerContext dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            DateTime now = _timeProvider.UtcNow;
            DateTime warnFrom = now + ConsentNotices.WeekOut;
            DateTime endedSince = ConsentNotices.EndedSince(now);

            // A user an admin has locked isn't told, they couldn't sign in to reconnect. Nor about a bank they've
            // paused, which is encrypted so it's checked once loaded
            var endingSoon = await dbContext.BankConnections
                .Where(x => x.Authorisations.Max(a => a.ConsentExpiresAt) <= warnFrom
                            && x.Authorisations.Max(a => a.ConsentExpiresAt) > endedSince)
                .Where(x => !dbContext.Users.Any(u =>
                    u.Id == x.UserId && u.LockoutEnd == FinanceTrackerUser.LockedByAdminUntil))
                .Select(static x => new { x.UserId, x.SyncPaused })
                .ToListAsync(cancellationToken);

            owners = endingSoon
                .Where(static x => !x.SyncPaused)
                .Select(static x => x.UserId)
                .Distinct()
                .ToList();
        }

        foreach (Guid owner in owners)
        {
            // A span for each owner, so a failure shows whose it was
            using Activity? ownerActivity =
                FinTrackActivitySources.App.StartUserActivity("Send consent notices", owner);
            ownerActivity?.SetTag(TelemetryTags.NotificationsRaised, 0);
            using IDisposable? logScope = _logger.BeginUserScope(owner);
            try
            {
                await using AsyncServiceScope scope = _serviceScopeFactory.CreateUserScope(owner);
                await scope.ServiceProvider.GetRequiredService<IConsentNotices>().NotifyAsync(cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                ownerActivity.RecordError(ex);
            }
        }
    }
}
