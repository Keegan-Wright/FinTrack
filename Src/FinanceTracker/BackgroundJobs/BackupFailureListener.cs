using FinanceTracker.Infrastructure.Backups;
using Quartz;
using Quartz.Extensibility;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Records a backup that failed once Quartz won't retry it, see <see cref="IBackupHealthService.RecordFailureAsync"/>,
/// so admins are told of a failure that stands rather than each attempt. Listens only to the backup job.
/// </summary>
public sealed class BackupFailureListener : IJobListener
{
    private readonly IBackupHealthService _backupHealthService;

    /// <param name="backupHealthService">Records the failure.</param>
    public BackupFailureListener(IBackupHealthService backupHealthService) =>
        _backupHealthService = backupHealthService;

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
