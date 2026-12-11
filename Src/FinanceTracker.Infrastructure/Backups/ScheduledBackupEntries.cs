namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// What's in a scheduled backup's zip, and the settings in its <c>keys.env</c>, shared by what writes it and what checks
/// it.
/// </summary>
public static class ScheduledBackupEntries
{
    /// <summary>
    /// What it holds, see <see cref="ScheduledBackupManifest"/>.
    /// </summary>
    public const string Manifest = "manifest.json";

    /// <summary>
    /// The key rings, as lines for FinTrack's <c>.env</c> file.
    /// </summary>
    public const string Keys = "keys.env";

    /// <summary>
    /// The database, in pg_dump's custom format.
    /// </summary>
    public const string Dump = "database.dump";

    /// <summary>
    /// The folder the documents' files go in, as they're kept, encrypted.
    /// </summary>
    public const string DocumentsFolder = "documents/";

    /// <summary>
    /// The column key ring's setting in <see cref="Keys"/>.
    /// </summary>
    public const string ColumnKeys = "FINTRACK_ENCRYPTION_KEYS";

    /// <summary>
    /// The column key ring's current key's setting in <see cref="Keys"/>.
    /// </summary>
    public const string ColumnCurrentKeyId = "FINTRACK_ENCRYPTION_CURRENT_KEY_ID";

    /// <summary>
    /// The backup key ring's setting in <see cref="Keys"/>.
    /// </summary>
    public const string BackupKeys = "FINTRACK_BACKUP_ENCRYPTION_KEYS";

    /// <summary>
    /// The backup key ring's current key's setting in <see cref="Keys"/>.
    /// </summary>
    public const string BackupCurrentKeyId = "FINTRACK_BACKUP_ENCRYPTION_CURRENT_KEY_ID";
}
