using FinanceTracker.Ai;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Services;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Data.Sqlite;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// An <see cref="AiService"/> over an in-memory database, with what a test turns on.
/// </summary>
public abstract class AiServiceTestBase : UnitTestBase, IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected TestCurrentUser CurrentUser { get; } = new();

    protected TestAiContextFactory ContextFactory { get; }

    protected AiServiceTestBase() => ContextFactory = new TestAiContextFactory(_connection);

    [Before(Test)]
    public async Task CreateDatabaseAsync()
    {
        await _connection.OpenAsync();
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        await context.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        ContextFactory.Dispose();
        GC.SuppressFinalize(this);
    }

    protected static AiSettings AllOff { get; } = new(AiEnabled: false, McpEnabled: false, ChatEnabled: false);

    protected static AiSettings AllOn { get; } = new(AiEnabled: true, McpEnabled: true, ChatEnabled: true);

    /// <summary>
    /// Only AI clients, on an install with no AI server.
    /// </summary>
    protected static AiSettings McpOnly { get; } = new(AiEnabled: true, McpEnabled: true, ChatEnabled: false);

    /// <summary>
    /// The service, with everything on unless <paramref name="settings"/> say otherwise.
    /// </summary>
    protected AiService Service(AiSettings? settings = null) =>
        new(CurrentUser, ContextFactory, settings ?? AllOn);
}
