namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// The models on the AI server and which of them users may use.
/// </summary>
public sealed class AiModelSettings
{
    /// <summary>
    /// Whether the AI server's address is set, through the <c>OLLAMA_ENDPOINT</c> environment variable.
    /// </summary>
    public bool Available { get; init; }

    /// <summary>
    /// Whether the AI server answered. Without it only the models already allowed are listed.
    /// </summary>
    public bool Reachable { get; init; }

    /// <summary>
    /// The models installed, and any allowed earlier that no longer are, in name order.
    /// </summary>
    public IReadOnlyList<AiModelSetting> Models { get; init; } = [];
}
