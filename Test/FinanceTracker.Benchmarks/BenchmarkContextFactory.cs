using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Persistence;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// Contexts on the benchmark's Postgres database, set up as the app's are, with the tests keyring.
/// </summary>
public sealed class BenchmarkContextFactory : IDbContextFactory<FinanceTrackerContext>
{
    private readonly DbContextOptions<FinanceTrackerContext> _options;

    /// <summary>
    /// Contexts on the database at <paramref name="connectionString"/>.
    /// </summary>
    public BenchmarkContextFactory(string connectionString)
    {
        _options = new DbContextOptionsBuilder<FinanceTrackerContext>()
            .UseIdentitySchema()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly("FinanceTracker.Infrastructure.Migrations");
                npgsql.CommandTimeout(FinanceTrackerContext.CommandTimeoutSeconds);
            })
            .Options;
    }

    /// <summary>
    /// The keyring the values are encrypted with.
    /// </summary>
    public IColumnEncryptionService Encryption { get; } = new ColumnEncryptionService(TestEncryptionKeys.Keyring());

    /// <inheritdoc/>
    public FinanceTrackerContext CreateDbContext() => new(_options, Encryption, TimeProvider.System);
}
