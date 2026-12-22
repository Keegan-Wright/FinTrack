using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupHealthService"/> over the one <see cref="StoredBackupHealth"/> row. Each change is reported to
/// <see cref="FinTrackMetrics.BackupHealthFound"/> as well.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it's only used when backups are turned on.
/// </remarks>
public sealed class BackupHealthService : IBackupHealthService
{
    /// <summary>
    /// The longest problem kept, as long as its column.
    /// </summary>
    private const int ProblemLength = 2000;

    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IBackupAdminNotices _backupAdminNotices;
    private readonly IBackupFolder _backupFolder;
    private readonly FinTrackMetrics _metrics;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BackupHealthService> _logger;

    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="backupAdminNotices">Tells admins.</param>
    /// <param name="backupFolder">The backups made, for the newest one's gauges.</param>
    /// <param name="metrics">Told whether backups need attention.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Its logger.</param>
    public BackupHealthService(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBackupAdminNotices backupAdminNotices, IBackupFolder backupFolder, FinTrackMetrics metrics,
        TimeProvider timeProvider, ILogger<BackupHealthService> logger)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _backupAdminNotices = backupAdminNotices;
        _backupFolder = backupFolder;
        _metrics = metrics;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<BackupHealth?> GetAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupHealth? stored = await context.BackupHealth.AsNoTracking()
            .SingleOrDefaultAsync(static x => x.Id == StoredBackupHealth.OnlyId, cancellationToken);

        if (stored is null)
        {
            return null;
        }

        return new BackupHealth(stored.FailingSince, stored.Problem, stored.CheckedAt, stored.CheckedBackup,
            stored.CheckPassed);
    }

    /// <inheritdoc/>
    public async Task RecordFailureAsync(string problem, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupHealth stored = await FindOrAddAsync(context, cancellationToken);
        DateTime failingSince = MarkFailing(stored, problem);
        await context.SaveChangesAsync(cancellationToken);
        _metrics.BackupHealthFound(true);

        await _backupAdminNotices.NotifyAsync(failingSince, stored.Problem!, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task RecordCheckAsync(BackupCheckResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);

        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupHealth stored = await FindOrAddAsync(context, cancellationToken);
        stored.CheckedAt = _timeProvider.UtcNow;
        stored.CheckedBackup = result.Backup;
        stored.CheckPassed = result.Outcome == BackupCheckOutcome.Passed;

        if (result.Outcome == BackupCheckOutcome.Failed)
        {
            DateTime failingSince = MarkFailing(stored, result.Problem ?? "The backup check failed.");
            await context.SaveChangesAsync(cancellationToken);
            _metrics.BackupHealthFound(true);
            await _backupAdminNotices.NotifyAsync(failingSince, stored.Problem!, cancellationToken);

            return;
        }

        if (result.Outcome == BackupCheckOutcome.Passed && stored.FailingSince is { } wasFailingSince)
        {
            stored.FailingSince = null;
            stored.Problem = null;
            _logger.LogBackupsRecovered(wasFailingSince);
        }

        await context.SaveChangesAsync(cancellationToken);
        _metrics.BackupHealthFound(stored.FailingSince is not null);
    }

    /// <inheritdoc/>
    public async Task ReportMetricsAsync(CancellationToken cancellationToken)
    {
        BackupHealth? health = await GetAsync(cancellationToken);
        _metrics.BackupHealthFound(health?.FailingSince is not null);

        FolderBackup? newest = _backupFolder.Newest();

        if (newest is null)
        {
            return;
        }

        FileInfo file = new(newest.Path);

        if (!file.Exists)
        {
            // Removed since the folder was read, the next backup reports one
            return;
        }

        _metrics.NewestBackupFound(new DateTimeOffset(DateTime.SpecifyKind(newest.MadeAt, DateTimeKind.Utc)),
            file.Length);
    }

    /// <summary>
    /// The row, added when there's none yet.
    /// </summary>
    /// <param name="context">The context to read and add through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<StoredBackupHealth> FindOrAddAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        StoredBackupHealth? stored = await context.BackupHealth
            .SingleOrDefaultAsync(static x => x.Id == StoredBackupHealth.OnlyId, cancellationToken);

        if (stored is not null)
        {
            return stored;
        }

        stored = new StoredBackupHealth();
        context.BackupHealth.Add(stored);

        return stored;
    }

    /// <summary>
    /// Records the problem, keeping when backups started failing if they already were.
    /// </summary>
    /// <param name="stored">The row.</param>
    /// <param name="problem">What's wrong.</param>
    /// <returns>When backups started failing.</returns>
    private DateTime MarkFailing(StoredBackupHealth stored, string problem)
    {
        _logger.LogBackupProblem(problem);

        stored.Problem = problem.Length > ProblemLength ? problem[..ProblemLength] : problem;
        stored.FailingSince ??= _timeProvider.UtcNow;

        return stored.FailingSince.Value;
    }
}
