namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// A Postgres program's version.
/// </summary>
/// <param name="Major">Its major version, which pg_dump's must match the server's.</param>
/// <param name="Text">The version as written, e.g. <c>18.7</c>.</param>
public sealed record PostgresClientVersion(int Major, string Text);
