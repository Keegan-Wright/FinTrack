namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// A question and its answer.
/// </summary>
public sealed class AiExchange
{
    /// <summary>
    /// What the user asked.
    /// </summary>
    public required string Question { get; init; }

    /// <summary>
    /// When they asked, in UTC.
    /// </summary>
    public DateTime AskedAt { get; init; }

    /// <summary>
    /// The answer, null when there isn't one, e.g. it's still being worked out or the app restarted meanwhile.
    /// </summary>
    public AiAnswer? Answer { get; init; }
}
