namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// The models the signed in user can choose, and the one they use.
/// </summary>
public sealed class AiModels
{
    /// <summary>
    /// Whether the AI server answered. Without it there are no models.
    /// </summary>
    public bool Reachable { get; init; }

    /// <summary>
    /// Who they run on, e.g. <c>Ollama</c>.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// The models an admin allows that are installed, in name order.
    /// </summary>
    public IReadOnlyList<AiModel> Models { get; init; } = [];

    /// <summary>
    /// The model used by anyone who hasn't chosen one, null when there are no models.
    /// </summary>
    public string? Default { get; init; }

    /// <summary>
    /// The model the user chose, null when they haven't, or it can't be used any more.
    /// </summary>
    public string? Chosen { get; init; }

    /// <summary>
    /// The model the user's questions go to, null when there are no models.
    /// </summary>
    public string? Current => Chosen ?? Default;
}
