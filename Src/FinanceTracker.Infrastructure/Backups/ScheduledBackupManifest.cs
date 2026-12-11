namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// What a scheduled backup holds, written into it as <c>manifest.json</c>, so a restore can be checked against it.
/// </summary>
public sealed record ScheduledBackupManifest
{
    /// <summary>
    /// The version of this layout, changed when the backup's files change.
    /// </summary>
    public const int CurrentFormat = 1;

    /// <summary>
    /// The layout's version, see <see cref="CurrentFormat"/>.
    /// </summary>
    public int Format { get; init; } = CurrentFormat;

    /// <summary>
    /// When the backup was made, in UTC.
    /// </summary>
    public required DateTime Created { get; init; }

    /// <summary>
    /// The FinTrack version that made it, whose migrations the database is at.
    /// </summary>
    public required string AppVersion { get; init; }

    /// <summary>
    /// The Postgres server's version, e.g. <c>18.1</c>.
    /// </summary>
    public required string PostgresVersion { get; init; }

    /// <summary>
    /// The pg_dump version that made the dump.
    /// </summary>
    public required string PgDumpVersion { get; init; }

    /// <summary>
    /// How many documents' files it holds, under <c>documents/</c>.
    /// </summary>
    public required int Documents { get; init; }

    /// <summary>
    /// Every table's rows as dumped, by <c>schema.table</c>, counted in the snapshot the dump was made from.
    /// </summary>
    public required IReadOnlyDictionary<string, long> Tables { get; init; }
}
