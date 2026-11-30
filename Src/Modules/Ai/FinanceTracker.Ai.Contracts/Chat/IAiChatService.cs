namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Asks questions about the signed in user's money. The server's asks a model, the browser's calls the server.
/// </summary>
public interface IAiChatService
{
    /// <summary>
    /// Asks a question and gives the answer as it arrives. Cancelling stops it, keeping what had arrived.
    /// </summary>
    /// <param name="ask">The question.</param>
    /// <param name="cancellationToken">Stops the answer.</param>
    IAsyncEnumerable<AiChatUpdate> AskAsync(AskAi ask, CancellationToken cancellationToken);
}
