namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Asks a question.
/// </summary>
public sealed class AskAi
{
    /// <summary>
    /// The longest question.
    /// </summary>
    public const int QuestionMaxLength = 4000;

    /// <summary>
    /// The conversation it carries on, null to start one.
    /// </summary>
    public Guid? ConversationId { get; set; }

    /// <summary>
    /// The question.
    /// </summary>
    public string Question { get; set; } = string.Empty;

    /// <summary>
    /// The model to ask, null for the one the user's questions usually go to.
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Whether the model thinks before it answers, which is slower. Kept with the conversation, and ignored for a
    /// model that can't.
    /// </summary>
    public bool Think { get; set; }
}
