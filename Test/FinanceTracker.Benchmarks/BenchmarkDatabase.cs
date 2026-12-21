using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Performance;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// A throwaway Postgres in Docker, migrated and given <see cref="PerformanceUser"/>'s history.
/// </summary>
public sealed class BenchmarkDatabase : IAsyncDisposable
{
    /// <summary>
    /// The same Postgres as the compose file runs.
    /// </summary>
    private const string Image = "docker.io/library/postgres:18.7";

    private const string Username = "benchmark-user";

    private readonly PostgreSqlContainer _container;

    private BenchmarkDatabase(PostgreSqlContainer container, Guid userId)
    {
        _container = container;
        UserId = userId;
    }

    /// <summary>
    /// The database's connection string.
    /// </summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <summary>
    /// The made up user's id.
    /// </summary>
    public Guid UserId { get; }

    /// <summary>
    /// Starts the database and seeds it, which takes a while for a big history.
    /// </summary>
    public static async Task<BenchmarkDatabase> StartAsync(CancellationToken cancellationToken)
    {
        PostgreSqlContainer container = new PostgreSqlBuilder(Image).Build();
        await container.StartAsync(cancellationToken);

        IDbContextFactory<FinanceTrackerContext> contexts =
            new BenchmarkContextFactory(container.GetConnectionString());

        await using (FinanceTrackerContext context = await contexts.CreateDbContextAsync(cancellationToken))
        {
            await context.Database.MigrateAsync(cancellationToken);
        }

        TestingScenario scenario = new(contexts, cancellationToken);
        await scenario.Do(s => s.UserScenario.WithUser(Username));
        await PerformanceUser.SeedAsync(scenario, Username, DateTime.UtcNow, contexts);

        return new BenchmarkDatabase(container, scenario.UserMappings[Username]);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
