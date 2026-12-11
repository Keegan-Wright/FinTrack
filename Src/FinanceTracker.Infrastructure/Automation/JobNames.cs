using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Infrastructure.Automation;

/// <summary>
/// The background jobs by the names Quartz keeps them under, the host's job classes are named the same.
/// </summary>
public static class JobNames
{
    /// <summary>
    /// A sync of every user's connections, on a schedule.
    /// </summary>
    public const string SyncAll = "SyncAllOpenBankingDetailsAsync";

    /// <summary>
    /// A sync of one user's connections, asked for by them, see <see cref="UserIdKey"/>.
    /// </summary>
    public const string SyncUser = "SyncUserOpenBankingDetailsAsync";

    /// <summary>
    /// Revokes tokens whose consent has lapsed, on a schedule.
    /// </summary>
    public const string MonitorTokens = "MonitorOpenBankingTokenExpirationAsync";

    /// <summary>
    /// Moves yearly events' savings goals on, on a schedule.
    /// </summary>
    public const string MoveGoalsOn = "MoveEventSavingsGoalsOnAsync";

    /// <summary>
    /// Deletes notifications read long enough ago, on a schedule.
    /// </summary>
    public const string PruneNotifications = "PruneReadNotificationsAsync";

    /// <summary>
    /// Tells users their API tokens expire soon or have, on a schedule.
    /// </summary>
    public const string NotifyTokens = "NotifyExpiringApiTokensAsync";

    /// <summary>
    /// Backs up the whole instance to the backup folder, on a schedule, only when backups are turned on.
    /// </summary>
    public const string Backup = BackupJobs.Backup;

    /// <summary>
    /// Checks the newest scheduled backup could be restored from, when backups are on.
    /// </summary>
    public const string BackupCheck = BackupJobs.Check;

    /// <summary>
    /// The job data key for the user a <see cref="SyncUser"/> run syncs.
    /// </summary>
    public const string UserIdKey = "userId";
}
