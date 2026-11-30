using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers.Ollama;
using FinanceTracker.Ai.Services;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Data.Sqlite;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// An <see cref="AiService"/> over an in-memory database, with the environment a test gives it.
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
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Ollama's settings, with <paramref name="endpoint"/> as its address, unset when null.
    /// </summary>
    protected static OllamaSettings Ollama(string? endpoint)
    {
        Uri? address = endpoint is null ? null : new Uri(endpoint);
        return new OllamaSettings(address, OllamaSettings.DefaultContextLength);
    }

    /// <summary>
    /// The service, with <paramref name="environmentEndpoint"/> as OLLAMA_ENDPOINT, unset when null.
    /// </summary>
    protected AiService Service(string? environmentEndpoint = null)
    {
        return new AiService(CurrentUser, ContextFactory, Ollama(environmentEndpoint));
    }
}
