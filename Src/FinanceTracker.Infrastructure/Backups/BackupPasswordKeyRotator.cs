using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Re-encrypts the saved backup password and its row's tag when either was written under an older backup key, as
/// <see cref="ContextEncryptionKeyRotator{TContext}"/> does the database's values. A row whose tag doesn't match is
/// left alone and logged, rather than tagged again and so made to look untouched.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it needs the backup key ring, only configured when backups are turned on.
/// </remarks>
public sealed class BackupPasswordKeyRotator : IEncryptionKeyRotator
{
    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IBackupPasswordProtector _backupPasswordProtector;
    private readonly ILogger<BackupPasswordKeyRotator> _logger;

    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="backupPasswordProtector">Encrypts the password and tags the row.</param>
    /// <param name="logger">Its logger.</param>
    public BackupPasswordKeyRotator(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBackupPasswordProtector backupPasswordProtector, ILogger<BackupPasswordKeyRotator> logger)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _backupPasswordProtector = backupPasswordProtector;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<int> RotateAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        StoredBackupSettings? stored = await context.BackupSettings
            .SingleOrDefaultAsync(x => x.Id == StoredBackupSettings.OnlyId, cancellationToken);

        if (stored is null || IsUnderCurrentKey(stored))
        {
            return 0;
        }

        if (!_backupPasswordProtector.IsTagValid(stored.Tag, stored.TagContent()))
        {
            _logger.LogBackupSettingsTampered();

            return 0;
        }

        string password = _backupPasswordProtector.Unprotect(stored.Password, stored.Id);
        stored.Password = _backupPasswordProtector.Protect(password, stored.Id);
        stored.Tag = _backupPasswordProtector.ComputeTag(stored.TagContent());

        await context.SaveChangesAsync(cancellationToken);

        _logger.LogBackupPasswordReencrypted(_backupPasswordProtector.CurrentKeyId);

        return 1;
    }

    /// <summary>
    /// Whether the password and the tag are both under the current key.
    /// </summary>
    /// <param name="stored">The saved row.</param>
    private bool IsUnderCurrentKey(StoredBackupSettings stored)
    {
        int currentKeyId = _backupPasswordProtector.CurrentKeyId;

        return _backupPasswordProtector.KeyIdOf(stored.Password) == currentKeyId &&
               _backupPasswordProtector.KeyIdOf(stored.Tag) == currentKeyId;
    }
}
