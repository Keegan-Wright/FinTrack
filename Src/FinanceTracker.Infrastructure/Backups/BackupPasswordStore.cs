using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupPasswordStore"/> over the database's one <see cref="StoredBackupSettings"/> row.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it needs the backup key ring, only configured when backups are turned on.
/// </remarks>
public sealed class BackupPasswordStore : IBackupPasswordStore
{
    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IBackupPasswordProtector _backupPasswordProtector;
    private readonly TimeProvider _timeProvider;

    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="backupPasswordProtector">Encrypts the password and tags the row.</param>
    /// <param name="timeProvider">The clock.</param>
    public BackupPasswordStore(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBackupPasswordProtector backupPasswordProtector, TimeProvider timeProvider)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _backupPasswordProtector = backupPasswordProtector;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<bool> HasPasswordAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await context.BackupSettings.AnyAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SavePasswordAsync(string password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        string protectedPassword = _backupPasswordProtector.Protect(password, StoredBackupSettings.OnlyId);

        StoredBackupSettings? stored = await context.BackupSettings
            .SingleOrDefaultAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);

        if (stored is null)
        {
            stored = new StoredBackupSettings { Password = protectedPassword, Tag = string.Empty };
            context.BackupSettings.Add(stored);
        }
        else
        {
            stored.Password = protectedPassword;
        }

        stored.Tag = _backupPasswordProtector.ComputeTag(stored.TagContent());
        stored.Updated = _timeProvider.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<string?> GetPasswordAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupSettings? stored = await context.BackupSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);

        if (stored is null)
        {
            return null;
        }

        if (!_backupPasswordProtector.IsTagValid(stored.Tag, stored.TagContent()))
        {
            throw new BackupSettingsTamperedException();
        }

        return _backupPasswordProtector.Unprotect(stored.Password, stored.Id);
    }
}
