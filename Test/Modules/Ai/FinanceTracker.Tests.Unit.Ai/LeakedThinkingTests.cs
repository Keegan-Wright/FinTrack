using System.Text.Json;
using FinanceTracker.Ai.Providers;
using Microsoft.Extensions.AI;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public sealed class LeakedThinkingTests : IDisposable
{
    private readonly StubOllama _ollama = new();

    public void Dispose() => _ollama.Dispose();

    [Test]
    [Arguments("{{ if .Thinking }}<think>{{ .Thinking }}</think>{{ end }}<think>", false)]
    [Arguments("{{ if $.IsThinkSet }}<think>{{ end }}", false)]
    [Arguments("{{ if and $.IsThinkSet (not $.Think) }}<think></think>{{ end }}", true)]
    [Arguments("{{ .Prompt }}", true)]
    public async Task GetAbilitiesAsync_TemplateThatAlwaysThinks_CantBeTold(string template, bool expected)
    {
        // Arrange
        _ollama.Answer("/api/show", JsonSerializer.Serialize(new
        {
            details = new { }, model_info = new { }, template, capabilities = new[] { "tools", "thinking" }
        }));

        // Act
        AiModelAbilities abilities = await _ollama.Provider().GetAbilitiesAsync("any", CancellationToken);

        // Assert
        await Assert.That(abilities.Thinking).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Hmm, wait.|</think>|You spent 5.", "You spent 5.")]
    [Arguments("<think>Hmm|</thi|nk>\n\nYou |spent 5.", "You spent 5.")]
    [Arguments("You |spent 5.", "You spent 5.")]
    [Arguments("<think>Hmm, and never|ends", "")]
    public async Task ToldNotToThink_ThinkingIsDropped(string parts, string expected)
    {
        // Act
        string text = string.Concat(await AskAsync(think: false, parts));

        // Assert
        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    public async Task ToldNotToThink_AfterTheThinking_TextIsPassedOnAsItArrives()
    {
        // Act
        List<string> texts = await AskAsync(think: false, "Hmm</think>You |spent |5.");

        // Assert
        await Assert.That(texts).IsEquivalentTo(["You ", "spent ", "5."], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(true)]
    [Arguments(null)]
    public async Task NotToldNotToThink_TextIsPassedOnAsItIs(bool? think)
    {
        // Act
        List<string> texts = await AskAsync(think, "You |spent 5.");

        // Assert
        await Assert.That(texts).IsEquivalentTo(["You ", "spent 5."], CollectionOrdering.Matching);
    }

    private async Task<List<string>> AskAsync(bool? think, string parts)
    {
        string[] texts = parts.Split('|');

        _ollama.Answer("/api/chat", string.Join('\n', texts.Select((x, i) => JsonSerializer.Serialize(new
        {
            model = "any",
            created_at = "2026-11-01T00:00:00Z",
            message = new { role = "assistant", content = x },
            done = i == texts.Length - 1,
            done_reason = "stop"
        }))));

        using IChatClient client = _ollama.Provider().CreateChatClient("any", think);
        List<string> received = [];

        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("Hi",
                           cancellationToken: CancellationToken))
        {
            if (update.Text.Length > 0)
            {
                received.Add(update.Text);
            }
        }

        return received;
    }

    private static CancellationToken CancellationToken => TestContext.Current!.Execution.CancellationToken;
}
