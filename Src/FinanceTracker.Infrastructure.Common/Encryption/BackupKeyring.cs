namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// The backup key ring, kept apart from the column keys and used for nothing but the scheduled backup's stored zip
/// password. Written and rotated as the column keys are, see <see cref="EncryptionConfiguration"/>.
/// </summary>
/// <param name="Configuration">Its keys and the one new values are written with.</param>
public sealed record BackupKeyring(EncryptionConfiguration Configuration);
