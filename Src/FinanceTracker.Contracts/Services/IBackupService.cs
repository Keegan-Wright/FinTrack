using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Scheduled backups of the whole instance, admins only.
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// The settings and the backups made so far, or only that they're off.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<BackupStatus> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves the schedule, how many are kept and, when given, a new password. Validate the request with
    /// <see cref="Validation.SaveBackupSettingsValidator"/> first.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">Backups are off, or no password is saved and none was given.
    /// </exception>
    Task SaveSettingsAsync(SaveBackupSettings request, CancellationToken cancellationToken);

    /// <summary>
    /// Queues a backup straight away, on top of the schedule. It shows in the job's runs on the Automation page.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">Backups are off, or no password is saved.</exception>
    /// <exception cref="Automation.JobAlreadyRunningException">A backup is running.</exception>
    Task BackUpNowAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues a check of the newest backup straight away, on top of the weekly one, e.g. after putting a problem right.
    /// It shows in the check job's runs on the Automation page.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">Backups are off.</exception>
    /// <exception cref="Automation.JobAlreadyRunningException">A check is running.</exception>
    Task CheckNowAsync(CancellationToken cancellationToken);
}
