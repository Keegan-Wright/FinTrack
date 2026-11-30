using FinanceTracker.Ai.Providers.Ollama;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.Tests.Unit.Ai;

public class OllamaSettingsTests
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("  ")]
    public async Task From_NoAddress_HasNone(string? endpoint)
    {
        // Act
        OllamaSettings settings = OllamaSettings.From(Environment(endpoint));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.Endpoint).IsNull();
            await Assert.That(settings.ContextLength).IsEqualTo(16384);
        }
    }

    [Test]
    [Arguments("http://ollama:11434", "http://ollama:11434/")]
    [Arguments("https://ai.example.test/ollama", "https://ai.example.test/ollama/")]
    [Arguments(" http://ollama:11434/ ", "http://ollama:11434/")]
    public async Task From_Address_EndsInASlash(string endpoint, string expected)
    {
        // Act
        OllamaSettings settings = OllamaSettings.From(Environment(endpoint));

        // Assert
        await Assert.That(settings.Endpoint).IsEqualTo(new Uri(expected));
    }

    [Test]
    [Arguments("ollama:11434")]
    [Arguments("ftp://ollama")]
    [Arguments("not an address")]
    public async Task From_NotAnAddress_IsRefused(string endpoint)
    {
        // Act and assert
        await Assert.That(() => OllamaSettings.From(Environment(endpoint))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task From_ContextLength_IsUsed()
    {
        // Act
        OllamaSettings settings = OllamaSettings.From(Environment(null, "32768"));

        // Assert
        await Assert.That(settings.ContextLength).IsEqualTo(32768);
    }

    [Test]
    [Arguments("0")]
    [Arguments("-1")]
    [Arguments("lots")]
    public async Task From_ContextLengthThatMakesNoSense_IsRefused(string contextLength)
    {
        // Act and assert
        await Assert.That(() => OllamaSettings.From(Environment(null, contextLength)))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task From_ContextLengthEmpty_UsesTheDefault()
    {
        // Act
        OllamaSettings settings = OllamaSettings.From(Environment(null, string.Empty));

        // Assert
        await Assert.That(settings.ContextLength).IsEqualTo(OllamaSettings.DefaultContextLength);
    }

    private static IConfiguration Environment(string? endpoint, string? contextLength = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [OllamaSettings.EndpointVariable] = endpoint,
                [OllamaSettings.ContextLengthVariable] = contextLength
            })
            .Build();
}
