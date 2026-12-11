namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Runs Postgres' <c>pg_dump</c>, found on the PATH, to copy the database.
/// </summary>
public interface IPostgresDumper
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
}
