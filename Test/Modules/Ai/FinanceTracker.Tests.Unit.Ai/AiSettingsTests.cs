using FinanceTracker.Ai;
using FinanceTracker.Ai.Providers.Ollama;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiSettingsTests
{
    private const string Address = "http://ollama.example.test:11434";

    [Test]
    public async Task From_NothingSet_IsAllOff()
    {
        // Act
        AiSettings settings = From(ai: null, mcp: null, chat: null);

        // Assert
        await Assert.That(settings).IsEqualTo(new AiSettings(false, false, false));
    }

    [Test]
    public async Task From_OnlyAiOn_LeavesTheRestOff()
    {
        // Act
        AiSettings settings = From(ai: "true", mcp: null, chat: string.Empty, Address);

        // Assert
        await Assert.That(settings).IsEqualTo(new AiSettings(true, false, false));
    }

    [Test]
    public async Task From_AiOff_TurnsTheRestOff()
    {
        // Act
        AiSettings settings = From(ai: "false", mcp: "true", chat: "true", Address);

        // Assert
        await Assert.That(settings).IsEqualTo(new AiSettings(false, false, false));
    }

    [Test]
    public async Task From_McpOnWithNoAiServer_IsOn()
    {
        // Act
        AiSettings settings = From(ai: "true", mcp: "True", chat: "false");

        // Assert
        await Assert.That(settings).IsEqualTo(new AiSettings(true, true, false));
    }

    [Test]
    public async Task From_AllOn_IsAllOn()
    {
        // Act
        AiSettings settings = From(ai: "true", mcp: "true", chat: "true", Address);

        // Assert
        await Assert.That(settings).IsEqualTo(new AiSettings(true, true, true));
    }

    [Test]
    public async Task From_ChatOnWithNoAiServer_IsRefused()
    {
        // Act and assert
        await Assert.That(() => From(ai: "true", mcp: null, chat: "true")).Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments("yes", null, null)]
    [Arguments(null, "1", null)]
    [Arguments(null, null, "on")]
    public async Task From_NotTrueOrFalse_IsRefused(string? ai, string? mcp, string? chat)
    {
        // Act and assert
        await Assert.That(() => From(ai, mcp, chat, Address)).Throws<InvalidOperationException>();
    }

    private static AiSettings From(string? ai, string? mcp, string? chat, string? endpoint = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [AiSettings.AiEnabledVariable] = ai,
                [AiSettings.McpEnabledVariable] = mcp,
                [AiSettings.ChatEnabledVariable] = chat,
                [OllamaSettings.EndpointVariable] = endpoint
            })
            .Build();

        return AiSettings.From(configuration, OllamaSettings.From(configuration));
    }
}
