using FinanceTracker.Infrastructure.Backups;

namespace FinanceTracker.Tests.Integration.Backups;

/// <summary>
/// Backup settings that are always <paramref name="settings"/>, so a test needn't save them in the shared database.
/// </summary>
/// <param name="settings">The settings it gives.</param>
internal sealed class FixedBackupSettings(BackupSettings settings) : IBackupSettingsService
{
    public Task<BackupSettings?> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult<BackupSettings?>(settings);

    public Task<BackupSettingsSummary?> GetSummaryAsync(CancellationToken cancellationToken) =>
        Task.FromResult<BackupSettingsSummary?>(new BackupSettingsSummary(settings.Keep, HasPassword: true));

    public Task SaveAsync(string? password, int keep, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
