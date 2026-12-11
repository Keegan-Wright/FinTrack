namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// How scheduled backups are going, one row for the whole instance. The last check of the newest backup, and since when
/// backups have needed attention, so admins are told once until they work again. A report, nothing reads it to decide
/// what a backup does, so unlike <see cref="StoredBackupSettings"/> it isn't tagged.
/// </summary>
public sealed class StoredBackupHealth
{
    /// <summary>
    /// The one row's id.
    /// </summary>
    public const int OnlyId = 1;

    /// <summary>
    /// Always <see cref="OnlyId"/>.
    /// </summary>
    public int Id { get; init; } = OnlyId;

    /// <summary>
    /// When backups started needing attention, in UTC, null while they're working.
    /// </summary>
    public DateTime? FailingSince { get; set; }

    /// <summary>
    /// What was last wrong, null while they're working.
    /// </summary>
    public string? Problem { get; set; }

    /// <summary>
    /// When the newest backup was last checked, in UTC, null before the first check.
    /// </summary>
    public DateTime? CheckedAt { get; set; }

    /// <summary>
    /// The backup last checked, null when there was none to check.
    /// </summary>
    public string? CheckedBackup { get; set; }

    /// <summary>
    /// Whether the last check passed.
    /// </summary>
    public bool CheckPassed { get; set; }
}
