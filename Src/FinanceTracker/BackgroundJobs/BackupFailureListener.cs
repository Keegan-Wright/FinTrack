using FinanceTracker.Infrastructure.Backups;
using Quartz;
using Quartz.Extensibility;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Records a backup that failed once Quartz won't retry it, see <see cref="IBackupHealthService.RecordFailureAsync"/>,
/// so admins are told of a failure that stands rather than each attempt. Listens only to the backup job. Tells admins'
/// pages again once it's recorded, as <see cref="JobChangedListener"/> may have before it was.
/// </summary>
public sealed class BackupFailureListener : IJobListener
{
    private readonly IBackupHealthService _backupHealthService;
    private readonly ISyncNotifier _syncNotifier;

    /// <param name="backupHealthService">Records the failure.</param>
    /// <param name="syncNotifier">Tells admins' pages it's recorded.</param>
    public BackupFailureListener(IBackupHealthService backupHealthService, ISyncNotifier syncNotifier)
    {
        _backupHealthService = backupHealthService;
        _syncNotifier = syncNotifier;
    }

    /// <inheritdoc/>
    public string Name => nameof(BackupFailureListener);

    /// <inheritdoc/>
    public ValueTask JobToBeExecuted(IJobExecutionContext context, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    /// <inheritdoc/>
    public ValueTask JobExecutionVetoed(IJobExecutionContext context, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;

    /// <inheritdoc/>
    public async ValueTask JobWasExecuted(IJobExecutionContext context, JobExecutionException? jobException,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Quartz decides on a retry before telling listeners, so a failure without one is the run's last word
        if (jobException is null || context.RetryScheduled)
        {
            return;
        }

        await _backupHealthService.RecordFailureAsync($"The backup failed. {Reason(jobException).Message}",
            cancellationToken);

        await _syncNotifier.JobChangedAsync(context.JobDetail.Key.Name);
    }

    /// <summary>
    /// What the job threw, from inside Quartz's own exceptions around it. Not the innermost, which would lose e.g.
    /// <see cref="BackupFailedException"/>'s message for the error under it.
    /// </summary>
    /// <param name="exception">What Quartz reported.</param>
    private static Exception Reason(Exception exception)
    {
        Exception reason = exception;

        while (reason is SchedulerException && reason.InnerException is not null)
        {
            reason = reason.InnerException;
        }

        return reason;
    }

    /// <inheritdoc/>
    public ValueTask JobProgressChanged(IJobExecutionContext context, FireInstanceProgress progress,
        CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
