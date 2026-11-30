namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Renames a conversation.
/// </summary>
public sealed class RenameAiConversation
{
    /// <summary>
    /// The longest title.
    /// </summary>
    public const int TitleMaxLength = 100;

    /// <summary>
    /// The new title.
    /// </summary>
    public string Title { get; set; } = string.Empty;
}
