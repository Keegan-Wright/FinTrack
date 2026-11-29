using System.Net;
using System.Text.Json;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Providers.Ollama;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public sealed class OllamaProviderTests : UnitTestBase, IDisposable
{
    private const string TwoModels =
        """
        {"models":[
          {"name":"qwen3:8b","model":"qwen3:8b","size":5200000000,"digest":"b","details":{"parameter_size":"8.2B"}},
          {"name":"gemma:2b","model":"gemma:2b","size":1700000000,"digest":"a","details":{"parameter_size":"3B"}}
        ]}
        """;

    private const string Answer =
        """
        {"model":"qwen3:8b","created_at":"2026-11-01T00:00:00Z","message":{"role":"assistant","content":"Hello"},"done":true,"done_reason":"stop","prompt_eval_count":10,"eval_count":5}

        """;

    private readonly StubOllama _ollama = new();

    public void Dispose() => _ollama.Dispose();

    [Test]
    public async Task GetModelsAsync_GivesTheModelsInNameOrder()
    {
        // Arrange
        _ollama.Answer("/api/tags", TwoModels);

        // Act
        IReadOnlyList<AiProviderModel> models = await _ollama.Provider().GetModelsAsync(CancellationToken);

        // Assert
        await Assert.That(models).IsEquivalentTo([
            new AiProviderModel("gemma:2b", "3B", 1700000000),
            new AiProviderModel("qwen3:8b", "8.2B", 5200000000)
        ]);
    }

    [Test]
    [Arguments("""["completion","tools","thinking"]""", true)]
    [Arguments("""["completion"]""", false)]
    [Arguments("[]", false)]
    public async Task CanUseToolsAsync_GoesByTheModelsCapabilities(string capabilities, bool expected)
    {
        // Arrange
        _ollama.Answer("/api/show", $$"""{"details":{},"model_info":{},"capabilities":{{capabilities}}}""");

        // Act
        bool canUseTools = await _ollama.Provider().CanUseToolsAsync("qwen3:8b", CancellationToken);

        // Assert
        await Assert.That(canUseTools).IsEqualTo(expected);
    }

    [Test]
    public async Task CanUseToolsAsync_NotInstalled_IsFalse()
    {
        // Arrange
        _ollama.Answer("/api/show", """{"error":"model 'gone' not found"}""", HttpStatusCode.NotFound);

        // Act
        bool canUseTools = await _ollama.Provider().CanUseToolsAsync("gone", CancellationToken);

        // Assert
        await Assert.That(canUseTools).IsFalse();
    }

    [Test]
    public async Task GetModelsAsync_ServerDown_IsUnavailable()
    {
        // Arrange
        _ollama.Failure = new HttpRequestException("Connection refused");

        // Act and assert
        await Assert.That(async () => await _ollama.Provider().GetModelsAsync(CancellationToken))
            .Throws<AiProviderUnavailableException>();
    }

    [Test]
    public async Task GetModelsAsync_TimesOut_IsUnavailable()
    {
        // Arrange
        _ollama.Failure = new TaskCanceledException("Timed out");

        // Act and assert
        await Assert.That(async () => await _ollama.Provider().GetModelsAsync(CancellationToken))
            .Throws<AiProviderUnavailableException>();
    }

    [Test]
    public async Task GetModelsAsync_CallerGivesUp_IsCancelledRatherThanUnavailable()
    {
        // Arrange
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        _ollama.Failure = new TaskCanceledException("Cancelled");

        // Act and assert
        await Assert.That(async () => await _ollama.Provider().GetModelsAsync(cancelled.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task CreateChatClient_SendsTheModelAndContextLengthOnEveryRequest()
    {
        // Arrange
        _ollama.Answer("/api/chat", Answer);
        using IChatClient client = _ollama.Provider(contextLength: 8192).CreateChatClient("qwen3:8b");

        // Act
        ChatResponse response = await client.GetResponseAsync("Hi", cancellationToken: CancellationToken);
        await client.GetResponseAsync("Hi again", cancellationToken: CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.Text).IsEqualTo("Hello");
            await Assert.That(_ollama.Requests).Count().IsEqualTo(2);
            foreach (string request in _ollama.Requests)
            {
                using JsonDocument sent = JsonDocument.Parse(request);
                await Assert.That(sent.RootElement.GetProperty("model").GetString()).IsEqualTo("qwen3:8b");
                await Assert.That(sent.RootElement.GetProperty("options").GetProperty("num_ctx").GetInt32())
                    .IsEqualTo(8192);
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(Failures))]
    public async Task FailureOf_GoesByWhatWasThrown(Exception exception, AiFailure expected)
    {
        // Act
        AiFailure failure = _ollama.Provider().FailureOf(exception);

        // Assert
        await Assert.That(failure).IsEqualTo(expected);
    }

    public static IEnumerable<Func<(Exception, AiFailure)>> Failures()
    {
        yield return static () => (new HttpRequestException("Connection refused"), AiFailure.Unavailable);
        yield return static () => (new TaskCanceledException("Timed out"), AiFailure.Unavailable);
        yield return static () => (new IOException("Went away"), AiFailure.Unavailable);
        yield return static () =>
            (new HttpRequestException("Not found", null, HttpStatusCode.NotFound), AiFailure.ModelMissing);
        yield return static () =>
            (new HttpRequestException("Broken", null, HttpStatusCode.InternalServerError), AiFailure.Other);
        yield return static () => (new InvalidOperationException(), AiFailure.Other);
    }
}
