namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Runs Postgres' client tools, found on the PATH. <c>pg_dump</c> to copy the database, and <c>pg_restore</c> to check
/// a copy can be read back.
/// </summary>
public interface IPostgresClient
{
    /// <summary>
    /// The installed pg_dump's version.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="BackupFailedException">pg_dump isn't installed or its version can't be read.</exception>
    Task<PostgresClientVersion> GetVersionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes the database to <paramref name="destination"/> in pg_dump's custom format, as it was in
    /// <paramref name="snapshot"/>.
    /// </summary>
    /// <param name="connectionString">The app's connection string.</param>
    /// <param name="snapshot">A snapshot exported by a transaction that stays open until this returns, so the dump
    /// matches what was counted in it.</param>
    /// <param name="destination">Where the dump goes.</param>
    /// <param name="cancellationToken">Stops the work, ending pg_dump.</param>
    /// <exception cref="BackupFailedException">pg_dump failed, with what it said.</exception>
    Task DumpAsync(string connectionString, string snapshot, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Has <c>pg_restore</c> list what a dump in pg_dump's custom format holds, which it can only do for one it can
    /// read.
    /// </summary>
    /// <param name="dump">The dump, read from where it is.</param>
    /// <param name="cancellationToken">Stops the work, ending pg_restore.</param>
    /// <returns>How many items it lists, e.g. tables, their data and indexes.</returns>
    /// <exception cref="BackupFailedException">pg_restore isn't installed or couldn't read the dump, with what it said.
    /// </exception>
    Task<int> ListAsync(Stream dump, CancellationToken cancellationToken);
}
