using System.Diagnostics;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Telemetry;
using Quartz;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Checks the newest scheduled backup could be restored from, see <see cref="IBackupChecker"/>, and records what it
/// found, which tells admins when it couldn't. Only scheduled when backups are turned on. A backup that fails the
/// check doesn't fail the run, the run fails only when the check itself can't be made.
/// </summary>
public class CheckScheduledBackupAsync : IJob
{
    private readonly IBackupChecker _backupChecker;
    private readonly IBackupHealthService _backupHealthService;

    /// <param name="backupChecker">Checks the backup.</param>
    /// <param name="backupHealthService">Records what it found.</param>
    public CheckScheduledBackupAsync(IBackupChecker backupChecker, IBackupHealthService backupHealthService)
    {
        _backupChecker = backupChecker;
        _backupHealthService = backupHealthService;
    }

    /// <inheritdoc/>
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        using Activity? activity = FinTrackActivitySources.App.StartActivity(nameof(CheckScheduledBackupAsync));

        BackupCheckResult result = await _backupChecker.CheckAsync(cancellationToken);
        await _backupHealthService.RecordCheckAsync(result, cancellationToken);

        activity?.AddEvent(new ActivityEvent($"{result.Outcome} {result.Backup}"));
    }
}
