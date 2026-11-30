using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Contracts;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Services;

/// <summary>
/// Saves the signed in user's questions and answers as they're asked. Listing, renaming and deleting conversations is
/// <see cref="IAiConversationService"/>.
/// </summary>
public interface IConversationService
{
    /// <summary>
    /// The conversation's turns so far, oldest first, none for a new one.
    /// </summary>
    /// <param name="conversationId">The conversation, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has none by that id.</exception>
    Task<List<ChatTurn>> GetTurnsAsync(Guid? conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a question, starting a conversation when it doesn't carry one on.
    /// </summary>
    /// <param name="conversationId">The conversation, null for a new one.</param>
    /// <param name="question">The question.</param>
    /// <param name="think">Whether models think before they answer in it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has none by that id.</exception>
    Task<AiConversationSummary> SaveQuestionAsync(Guid? conversationId, ChatMessage question, bool think,
        CancellationToken cancellationToken);

    /// <summary>
    /// Saves an answer, dropped when its conversation has been deleted meanwhile.
    /// </summary>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="answer">The answer's messages.</param>
    /// <param name="model">Who gave it.</param>
    /// <param name="state">How it ended.</param>
    /// <param name="stats">How long it took and how much the model read and wrote.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task SaveAnswerAsync(Guid conversationId, IList<ChatMessage> answer, AnsweringModel model, AiAnswerState state,
        AiAnswerStats stats, CancellationToken cancellationToken);
}
