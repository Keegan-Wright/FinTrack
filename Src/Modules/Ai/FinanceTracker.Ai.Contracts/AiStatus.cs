namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// Where AI stands for the signed in user.
/// </summary>
public sealed class AiStatus
{
    /// <summary>
    /// Whether the install has AI on, through the <c>AI_ENABLED</c> environment variable.
    /// </summary>
    public bool AiEnabled { get; init; }

    /// <summary>
    /// Whether users' own AI clients can connect through MCP, with AI on and the <c>MCP_ENABLED</c> environment
    /// variable.
    /// </summary>
    public bool McpEnabled { get; init; }

    /// <summary>
    /// Whether users can chat in the app, with AI on and the <c>CHAT_ENABLED</c> environment variable.
    /// </summary>
    public bool ChatEnabled { get; init; }

    /// <summary>
    /// Whether the user has turned AI on for themselves. Off until they do.
    /// </summary>
    public bool OptedIn { get; init; }
}
