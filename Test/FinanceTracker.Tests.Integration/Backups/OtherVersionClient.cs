using FinanceTracker.Infrastructure.Backups;

namespace FinanceTracker.Tests.Integration.Backups;

/// <summary>
/// A pg_dump of another major version than the server's, which should never be asked to dump.
/// </summary>
internal sealed class OtherVersionClient : IPostgresClient
{
    public Task<PostgresClientVersion> GetVersionAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new PostgresClientVersion(16, "16.4"));

    public Task DumpAsync(string connectionString, string snapshot, Stream destination,
        CancellationToken cancellationToken) =>
        throw new InvalidOperationException("A mismatched pg_dump was asked to dump.");

    public Task<int> ListAsync(Stream dump, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("A mismatched pg_restore was asked to list.");
}
