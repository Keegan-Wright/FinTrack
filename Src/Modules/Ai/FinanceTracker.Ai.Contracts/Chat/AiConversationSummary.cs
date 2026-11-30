namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// A conversation in the list.
/// </summary>
public sealed class AiConversationSummary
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
    /// When something was last asked in it, in UTC.
    /// </summary>
    public DateTime UpdatedAt { get; init; }
}
