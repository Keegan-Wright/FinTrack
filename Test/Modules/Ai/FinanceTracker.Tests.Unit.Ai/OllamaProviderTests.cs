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
    [Arguments("""["completion","tools","thinking"]""", true, true, false)]
    [Arguments("""["completion","tools"]""", true, false, false)]
    [Arguments("""["completion","vision","tools","thinking"]""", true, true, true)]
    [Arguments("""["completion"]""", false, false, false)]
    [Arguments("[]", false, false, false)]
    public async Task GetAbilitiesAsync_GoesByTheModelsCapabilities(string capabilities, bool tools, bool thinking,
        bool vision)
    {
        // Arrange
        _ollama.Answer("/api/show", $$"""{"details":{},"model_info":{},"capabilities":{{capabilities}}}""");

        // Act
        AiModelAbilities abilities = await _ollama.Provider().GetAbilitiesAsync("qwen3:8b", CancellationToken);

        // Assert
        await Assert.That(abilities).IsEqualTo(new AiModelAbilities(tools, thinking, vision));
    }

    [Test]
    // Ollama's own, then Jinja, each looking at whether to think
    [Arguments("{{ if .Think }}<think>{{ end }}", true)]
    [Arguments("{% if enable_thinking %}<think>{% endif %}", true)]
    [Arguments("assistant <think>", false)]
    public async Task GetAbilitiesAsync_ThinkingOnlyCountsWhenItCanBeTurnedOff(string template, bool thinking)
    {
        // Arrange
        _ollama.Answer("/api/show", JsonSerializer.Serialize(new
        {
            details = new { },
            model_info = new { },
            template,
            capabilities = new[] { "completion", "tools", "thinking" }
        }));

        // Act
        AiModelAbilities abilities = await _ollama.Provider().GetAbilitiesAsync("any", CancellationToken);

        // Assert
        await Assert.That(abilities.Thinking).IsEqualTo(thinking);
    }

    [Test]
    public async Task GetAbilitiesAsync_NotInstalled_IsNone()
    {
        // Arrange
        _ollama.Answer("/api/show", """{"error":"model 'gone' not found"}""", HttpStatusCode.NotFound);

        // Act
        AiModelAbilities abilities = await _ollama.Provider().GetAbilitiesAsync("gone", CancellationToken);

        // Assert
        await Assert.That(abilities).IsEqualTo(AiModelAbilities.None);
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
        using IChatClient client = _ollama.Provider(contextLength: 8192).CreateChatClient("qwen3:8b", think: null);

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
    public async Task CreateChatClient_Photo_GoesAsAnImageOfTheMessage()
    {
        // Arrange
        _ollama.Answer("/api/chat", Answer);
        using IChatClient client = _ollama.Provider().CreateChatClient("qwen3.5:9b", think: false);
        byte[] photo = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

        // Act
        await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, [new TextContent("Read this receipt."), new DataContent(photo, "image/jpeg")])],
            cancellationToken: CancellationToken);

        // Assert
        using JsonDocument sent = JsonDocument.Parse(_ollama.Requests.Single());
        JsonElement message = sent.RootElement.GetProperty("messages")[0];
        using (Assert.Multiple())
        {
            await Assert.That(message.GetProperty("content").GetString()).IsEqualTo("Read this receipt.");
            await Assert.That(message.GetProperty("images")[0].GetString()).IsEqualTo(Convert.ToBase64String(photo));
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments(true)]
    [Arguments(false)]
    public async Task CreateChatClient_SaysWhetherToThinkOnlyToOneThatCan(bool? think)
    {
        // Arrange
        _ollama.Answer("/api/chat", Answer);
        using IChatClient client = _ollama.Provider().CreateChatClient("qwen3:8b", think);

        // Act
        await client.GetResponseAsync("Hi", cancellationToken: CancellationToken);

        // Assert
        using JsonDocument sent = JsonDocument.Parse(_ollama.Requests.Single());
        bool? asked = null;
        if (sent.RootElement.TryGetProperty("think", out JsonElement value))
        {
            asked = value.GetBoolean();
        }

        await Assert.That(asked).IsEqualTo(think);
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
