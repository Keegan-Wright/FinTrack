using FinanceTracker.Infrastructure.Backups;

namespace FinanceTracker.Tests.Integration.Backups;

/// <summary>
/// Postgres 18's client tools run in the Postgres image, so the machine needn't have them. On the host's network to
/// reach the AppHost's port, and given its input for a dump to list.
/// </summary>
internal static class PostgresInDocker
{
    /// <summary>
    /// The client, each tool a throwaway container.
    /// </summary>
    public static PostgresClient Client { get; } = new("docker",
        ["run", "--rm", "-i", "--network", "host", "-e", "PGPASSWORD", "-e", "PGSSLMODE", "postgres:18.7"]);
}
