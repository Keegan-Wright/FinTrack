using FinanceTracker.Contracts.Automation;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Common.Automation;
using Quartz;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupService"/> when backups are on. The schedule is the backup job's Quartz trigger, only changed on
/// the Automation page, and the rest is <see cref="IBackupSettingsService"/>'s row.
/// </summary>
/// <remarks>
/// Registered by hand, with <see cref="DisabledBackupService"/> in its place when backups are off.
/// </remarks>
public sealed class BackupService : IBackupService
{
    private readonly IBackupSettingsService _backupSettingsService;
    private readonly IBackupHealthService _backupHealthService;
    private readonly IBackupFolder _backupFolder;
    private readonly IAutomationService _automationService;
    private readonly ISchedulerFactory _schedulerFactory;
    private readonly TimeProvider _timeProvider;

    /// <param name="backupSettingsService">The saved password and how many are kept.</param>
    /// <param name="backupHealthService">How backups and their checks are going.</param>
    /// <param name="backupFolder">The backups made.</param>
    /// <param name="automationService">Reads and runs the backup job.</param>
    /// <param name="schedulerFactory">Gives Quartz's scheduler, for the job's next run.</param>
    /// <param name="timeProvider">The clock.</param>
    public BackupService(IBackupSettingsService backupSettingsService, IBackupHealthService backupHealthService,
        IBackupFolder backupFolder, IAutomationService automationService, ISchedulerFactory schedulerFactory,
        TimeProvider timeProvider)
    {
        _backupSettingsService = backupSettingsService;
        _backupHealthService = backupHealthService;
        _backupFolder = backupFolder;
        _automationService = automationService;
        _schedulerFactory = schedulerFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<BackupStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        BackupSettingsSummary? settings = null;
        bool rejected = false;

        try
        {
            settings = await _backupSettingsService.GetSummaryAsync(cancellationToken);
        }
        catch (BackupSettingsTamperedException)
        {
            rejected = true;
        }

        AutomationCron job = await BackupJobAsync(cancellationToken);
        BackupHealth? health = await _backupHealthService.GetAsync(cancellationToken);

        return new BackupStatus
        {
            IsEnabled = true,
            HasPassword = settings?.HasPassword ?? false,
            SettingsRejected = rejected,
            Keep = settings?.Keep ?? BackupKeepRules.Default,
            IsScheduled = job.IsEnabled,
            NextRun = await NextRunAsync(job, cancellationToken),
            Backups = _backupFolder.List(),
            LastChecked = ToLocal(health?.CheckedAt),
            LastCheckedBackup = health?.CheckedBackup,
            LastCheckPassed = health?.CheckPassed ?? false,
            Problem = health?.Problem,
            FailingSince = ToLocal(health?.FailingSince)
        };
    }

    /// <inheritdoc/>
    public async Task SaveSettingsAsync(SaveBackupSettings request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            await _backupSettingsService.SaveAsync(request.Password, request.Keep, cancellationToken);
        }
        catch (BackupSettingsTamperedException ex)
        {
            // Said as a rule the page shows, putting it right is saving the password again
            throw new InvalidOperationException(ex.Message, ex);
        }
    }

    /// <inheritdoc/>
    public async Task BackUpNowAsync(CancellationToken cancellationToken)
    {
        BackupSettingsSummary? settings;

        try
        {
            settings = await _backupSettingsService.GetSummaryAsync(cancellationToken);
        }
        catch (BackupSettingsTamperedException ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }

        if (settings is not { HasPassword: true })
        {
            throw new InvalidOperationException("Set a password for the backups first.");
        }

        await _automationService.RunNowAsync(JobNames.Backup, cancellationToken);
    }

    /// <inheritdoc/>
    public Task CheckNowAsync(CancellationToken cancellationToken) =>
        _automationService.RunNowAsync(JobNames.BackupCheck, cancellationToken);

    /// <summary>
    /// A UTC time in the server's local time, null kept as null.
    /// </summary>
    /// <param name="utc">The time, in UTC.</param>
    private DateTime? ToLocal(DateTime? utc)
    {
        if (utc is null)
        {
            return null;
        }

        return _timeProvider.ToLocal(utc.Value);
    }

    /// <summary>
    /// The backup job's schedule.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The job isn't scheduled, which startup does when backups are on.
    /// </exception>
    private async Task<AutomationCron> BackupJobAsync(CancellationToken cancellationToken)
    {
        await foreach (AutomationCron job in _automationService.GetJobsAsync(cancellationToken))
        {
            if (job.Function == JobNames.Backup)
            {
                return job;
            }
        }

        throw new InvalidOperationException("The backup job isn't scheduled.");
    }

    /// <summary>
    /// When the job next runs, in the server's local time, null when it's turned off.
    /// </summary>
    /// <param name="job">The backup job's schedule.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DateTime?> NextRunAsync(AutomationCron job, CancellationToken cancellationToken)
    {
        if (!job.IsEnabled)
        {
            return null;
        }

        IScheduler scheduler = await _schedulerFactory.GetScheduler(cancellationToken);
        ITrigger? trigger = await scheduler.GetTrigger(JobSchedules.KeyFor(JobNames.Backup), cancellationToken);
        DateTimeOffset? next = trigger?.NextFireTimeUtc;

        if (next is null)
        {
            return null;
        }

        return _timeProvider.ToLocal(next.Value.UtcDateTime);
    }
}
