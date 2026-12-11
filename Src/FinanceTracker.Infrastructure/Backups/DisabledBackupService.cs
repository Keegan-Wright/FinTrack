using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupService"/> when backups are off, as no backup folder is configured. It says they're off and
/// refuses changes.
/// </summary>
/// <remarks>
/// Registered by hand, in <see cref="BackupService"/>'s place.
/// </remarks>
public sealed class DisabledBackupService : IBackupService
{
    private const string Off = "Scheduled backups are off. Set BACKUP_PATH to turn them on.";

    /// <inheritdoc/>
    public Task<BackupStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new BackupStatus { IsEnabled = false });

    /// <inheritdoc/>
    public Task SaveSettingsAsync(SaveBackupSettings request, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Off);

    /// <inheritdoc/>
    public Task BackUpNowAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(Off);

    /// <inheritdoc/>
    public Task CheckNowAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(Off);
}
