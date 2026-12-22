using System.Data.Common;
using FinanceTracker.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// Counts what the app runs in its database with Postgres' <c>pg_stat_statements</c>, which the AppHost loads.
/// </summary>
public static class DatabaseStatements
{
    /// <summary>
    /// The app's statements, leaving out these reads of them.
    /// </summary>
    private const string ReadSql = """
        select coalesce(sum(calls), 0)::bigint, coalesce(sum(total_exec_time), 0)::float8
        from pg_stat_statements
        where dbid = (select oid from pg_database where datname = current_database())
          and query not like '%pg_stat_statements%'
        """;

    /// <summary>
    /// Adds the extension to the database, so it can be read.
    /// </summary>
    /// <param name="contexts">Contexts on the app's database.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task EnableAsync(IDbContextFactory<FinanceTrackerContext> contexts,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context = await contexts.CreateDbContextAsync(cancellationToken);

        await context.Database.ExecuteSqlRawAsync("create extension if not exists pg_stat_statements",
            cancellationToken);
    }

    /// <summary>
    /// Starts counting again from nothing.
    /// </summary>
    /// <param name="contexts">Contexts on the app's database.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task ResetAsync(IDbContextFactory<FinanceTrackerContext> contexts,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context = await contexts.CreateDbContextAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync("select pg_stat_statements_reset()", cancellationToken);
    }

    /// <summary>
    /// What's been run since <see cref="ResetAsync"/>.
    /// </summary>
    /// <param name="contexts">Contexts on the app's database.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<DatabaseUsage> ReadAsync(IDbContextFactory<FinanceTrackerContext> contexts,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context = await contexts.CreateDbContextAsync(cancellationToken);
        DbConnection connection = context.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = ReadSql;
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);

        return new DatabaseUsage(reader.GetInt64(0), TimeSpan.FromMilliseconds(reader.GetDouble(1)));
    }
}
