using FinanceTracker.Ai.Providers.Ollama;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.Ai;

/// <summary>
/// What of AI the install has turned on, from the environment. Each user still turns AI on for themselves.
/// </summary>
/// <param name="AiEnabled">Whether AI is on. Nothing else is without it.</param>
/// <param name="McpEnabled">Whether users' own AI clients can connect through MCP.</param>
/// <param name="ChatEnabled">Whether users can chat with a model in the app.</param>
public sealed record AiSettings(bool AiEnabled, bool McpEnabled, bool ChatEnabled)
{
    /// <summary>
    /// The environment variable turning AI on.
    /// </summary>
    public const string AiEnabledVariable = "AI_ENABLED";

    /// <summary>
    /// The environment variable turning MCP on.
    /// </summary>
    public const string McpEnabledVariable = "MCP_ENABLED";

    /// <summary>
    /// The environment variable turning the chat on.
    /// </summary>
    public const string ChatEnabledVariable = "CHAT_ENABLED";

    /// <summary>
    /// The settings in <paramref name="configuration"/>. Everything is off unless it's turned on.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <param name="ollamaSettings">Says whether the chat has an AI server to run on.</param>
    /// <exception cref="InvalidOperationException">One of them can't be used.</exception>
    public static AiSettings From(IConfiguration configuration, OllamaSettings ollamaSettings)
    {
        bool aiEnabled = IsOn(configuration, AiEnabledVariable);
        bool mcpEnabled = IsOn(configuration, McpEnabledVariable);
        bool chatEnabled = IsOn(configuration, ChatEnabledVariable);

        if (!aiEnabled)
        {
            return new AiSettings(false, false, false);
        }

        if (chatEnabled && ollamaSettings.Endpoint is null)
        {
            throw new InvalidOperationException(
                $"{ChatEnabledVariable} needs {OllamaSettings.EndpointVariable} to be set.");
        }

        return new AiSettings(true, mcpEnabled, chatEnabled);
    }

    /// <summary>
    /// Whether a setting is on, off when it isn't set.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <param name="variable">The setting's name.</param>
    /// <exception cref="InvalidOperationException">It isn't true or false.</exception>
    private static bool IsOn(IConfiguration configuration, string variable)
    {
        string? value = configuration[variable];

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!bool.TryParse(value, out bool isOn))
        {
            throw new InvalidOperationException($"{variable} has to be true or false.");
        }

        return isOn;
    }
}
