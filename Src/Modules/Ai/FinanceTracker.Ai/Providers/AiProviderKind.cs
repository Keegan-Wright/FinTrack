namespace FinanceTracker.Ai.Providers;

/// <summary>
/// The kinds of service a model can run on.
/// </summary>
public enum AiProviderKind
{
    /// <summary>
    /// The install's own Ollama server, shared by everyone.
    /// </summary>
    Ollama = 1
}
