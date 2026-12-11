using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Common.Automation;

namespace FinanceTracker.BackgroundJobs;

/// <summary>
/// The backup jobs that run on a schedule, with the schedule each is given the first time the app starts with backups
/// on, declared to Quartz in <c>AddFinTrackBackups</c>. Apart from <see cref="ScheduledJobs"/>, as they're only there
/// when backups are on. Like the others, changes made on the Backups or Automation page are kept from then on.
/// </summary>
public static class BackupScheduledJobs
{
    /// <summary>
    /// Every scheduled backup job. The backup runs every day at 03:00 UTC.
    /// </summary>
    public static IReadOnlyList<ScheduledJob> All { get; } =
    [
        new(JobNames.Backup, "Backs up every user's data, and the keys to read it, to the backup folder",
            "0 0 3 * * ?", 1, [10, 20, 30])
    ];
}
