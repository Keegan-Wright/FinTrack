using System.Diagnostics;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Telemetry;
using Quartz;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// Makes a scheduled backup of the whole instance, see <see cref="IBackupRunner"/>. Only scheduled when backups are
/// turned on. A failure fails the run, so it's retried and shows on the Automation page with why.
/// </summary>
public class RunScheduledBackupAsync : IJob
{
    private readonly IBackupRunner _backupRunner;

    /// <param name="backupRunner">Makes the backup.</param>
    public RunScheduledBackupAsync(IBackupRunner backupRunner) => _backupRunner = backupRunner;

    /// <inheritdoc/>
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        using Activity? activity = FinTrackActivitySources.App.StartActivity(nameof(RunScheduledBackupAsync));

        BackupFile backup = await _backupRunner.RunAsync(cancellationToken);

        activity?.AddEvent(new ActivityEvent($"Made {backup.Name}, {backup.Size} bytes"));
    }
}
