using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupSettingsService"/> over the database's one <see cref="StoredBackupSettings"/> row.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it needs the backup key ring, only configured when backups are turned on.
/// </remarks>
public sealed class BackupSettingsService : IBackupSettingsService
{
    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IBackupPasswordProtector _backupPasswordProtector;
    private readonly TimeProvider _timeProvider;

    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="backupPasswordProtector">Encrypts the password and tags the row.</param>
    /// <param name="timeProvider">The clock.</param>
    public BackupSettingsService(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBackupPasswordProtector backupPasswordProtector, TimeProvider timeProvider)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _backupPasswordProtector = backupPasswordProtector;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<BackupSettings?> GetAsync(CancellationToken cancellationToken)
    {
        StoredBackupSettings? stored = await FindAsync(cancellationToken);

        if (stored is null)
        {
            return null;
        }

        return new BackupSettings(_backupPasswordProtector.Unprotect(stored.Password, stored.Id), stored.Keep);
    }

    /// <inheritdoc/>
    public async Task<BackupSettingsSummary?> GetSummaryAsync(CancellationToken cancellationToken)
    {
        StoredBackupSettings? stored = await FindAsync(cancellationToken);

        if (stored is null)
        {
            return null;
        }

        return new BackupSettingsSummary(stored.Keep, HasPassword: true);
    }

    /// <inheritdoc/>
    public async Task SaveAsync(string? password, int keep, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupSettings? stored = await context.BackupSettings
            .SingleOrDefaultAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);

        if (stored is null)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException("Set a password for the backups first.");
            }

            stored = new StoredBackupSettings { Password = string.Empty, Tag = string.Empty };
            context.BackupSettings.Add(stored);
        }
        else if (string.IsNullOrEmpty(password))
        {
            // Changing what's kept on a row changed outside the app would tag the change as genuine. A new password
            // replaces everything that was on it, which is how it's put right
            EnsureTagValid(stored);
        }

        if (!string.IsNullOrEmpty(password))
        {
            stored.Password = _backupPasswordProtector.Protect(password, StoredBackupSettings.OnlyId);
        }

        stored.Keep = keep;
        stored.Tag = _backupPasswordProtector.ComputeTag(stored.TagContent());
        stored.Updated = _timeProvider.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The saved row with its tag checked, null when there isn't one.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="BackupSettingsTamperedException">It doesn't match its tag.</exception>
    private async Task<StoredBackupSettings?> FindAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupSettings? stored = await context.BackupSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);

        if (stored is not null)
        {
            EnsureTagValid(stored);
        }

        return stored;
    }

    /// <summary>
    /// Refuses a row whose tag doesn't match it.
    /// </summary>
    /// <param name="stored">The saved row.</param>
    /// <exception cref="BackupSettingsTamperedException">It doesn't match its tag.</exception>
    private void EnsureTagValid(StoredBackupSettings stored)
    {
        if (!_backupPasswordProtector.IsTagValid(stored.Tag, stored.TagContent()))
        {
            throw new BackupSettingsTamperedException();
        }
    }
}
