namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// The signed in user's conversations. The server's works on the database, the browser's calls the server.
/// </summary>
public interface IAiConversationService
{
    /// <summary>
    /// The user's conversations, latest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AiConversationSummary>> GetConversationsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One conversation in full, null when the user has none by that id.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiConversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Renames a conversation.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="rename">The new title.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether the user has one by that id.</returns>
    Task<bool> RenameConversationAsync(Guid id, RenameAiConversation rename, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a conversation.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether the user had one by that id.</returns>
    Task<bool> DeleteConversationAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes all the user's conversations.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task DeleteAllConversationsAsync(CancellationToken cancellationToken);
}
