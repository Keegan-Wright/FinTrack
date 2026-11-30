namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// A conversation in full.
/// </summary>
public sealed class AiConversation
{
    /// <summary>
    /// Its id.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// Its title, the first question until it's renamed.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Whether models think before they answer in it.
    /// </summary>
    public bool Think { get; init; }

    /// <summary>
    /// Its questions and answers, oldest first.
    /// </summary>
    public IReadOnlyList<AiExchange> Exchanges { get; init; } = [];
}
