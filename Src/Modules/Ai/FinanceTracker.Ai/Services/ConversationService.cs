using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Contracts;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Services;

/// <inheritdoc cref="IConversationService"/>
/// <param name="currentUser">The signed in user.</param>
/// <param name="contextFactory">Makes the contexts it reads and saves through.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class ConversationService(ICurrentUser currentUser,
    IDbContextFactory<FinanceTrackerAiContext> contextFactory, TimeProvider timeProvider) : IConversationService
{
    /// <summary>
    /// How much of the first question is the title.
    /// </summary>
    private const int TitleFromQuestionLength = 60;

    /// <inheritdoc/>
    public async Task<List<ChatTurn>> GetTurnsAsync(Guid? conversationId, CancellationToken cancellationToken)
    {
        if (conversationId is null)
        {
            return [];
        }

        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await FindAsync(context, conversationId.Value, cancellationToken);

        List<MessageEntity> messages = await Messages(context, conversationId.Value).AsNoTracking()
            .OrderBy(x => x.Position)
            .ToListAsync(cancellationToken);

        return ChatTurn.From(messages);
    }

    /// <inheritdoc/>
    public async Task<AiConversationSummary> SaveQuestionAsync(Guid? conversationId, ChatMessage question,
        bool think, CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        ConversationEntity conversation;

        if (conversationId is { } id)
        {
            conversation = await FindAsync(context, id, cancellationToken);
            conversation.UpdatedAt = now;
            conversation.Think = think;
        }
        else
        {
            conversation = new ConversationEntity
            {
                UserId = currentUser.UserId,
                Id = Guid.CreateVersion7(),
                Title = TitleFrom(question.Text),
                Think = think,
                UpdatedAt = now
            };

            context.Conversations.Add(conversation);
        }

        int position = await NextPositionAsync(context, conversation.Id, cancellationToken);
        context.Messages.Add(Message(conversation.Id, position, question, now));
        await context.SaveChangesAsync(cancellationToken);

        return AiConversationService.ToSummary(conversation);
    }

    /// <inheritdoc/>
    public async Task SaveAnswerAsync(Guid conversationId, IList<ChatMessage> answer, AnsweringModel model,
        AiAnswerState state, AiAnswerStats stats, CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        if (!await context.Conversations.AnyAsync(
                x => x.UserId == currentUser.UserId && x.Id == conversationId, cancellationToken))
        {
            return;
        }

        int position = await NextPositionAsync(context, conversationId, cancellationToken);

        foreach (ChatMessage message in answer)
        {
            context.Messages.Add(Message(conversationId, position, message, stats.EndedAt));
            position++;
        }

        // Always ends with a message saying who answered and how it went, an empty one when nothing arrived
        context.Messages.Add(new MessageEntity
        {
            UserId = currentUser.UserId,
            ConversationId = conversationId,
            Position = position,
            Content = MessageJson.Write(new ChatMessage(ChatRole.Assistant, [])),
            SaidAt = stats.EndedAt,
            Provider = model.Provider,
            Model = model.Name,
            State = state,
            DurationMilliseconds = (long)stats.Duration.TotalMilliseconds,
            TokensRead = stats.TokensRead,
            TokensWritten = stats.TokensWritten
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// A title from the first question.
    /// </summary>
    /// <param name="question">The question.</param>
    private static string TitleFrom(string question)
    {
        string title = question.ReplaceLineEndings(" ").Trim();

        if (title.Length <= TitleFromQuestionLength)
        {
            return title;
        }

        return title[..TitleFromQuestionLength].TrimEnd();
    }

    /// <summary>
    /// One of the user's conversations.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="id">The conversation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has none by that id.</exception>
    private async Task<ConversationEntity> FindAsync(FinanceTrackerAiContext context, Guid id,
        CancellationToken cancellationToken) =>
        await context.Conversations
            .SingleOrDefaultAsync(x => x.UserId == currentUser.UserId && x.Id == id, cancellationToken)
        ?? throw new NotFoundException($"No conversation {id} of the user's was found.");

    /// <summary>
    /// The messages of one of the user's conversations.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="conversationId">The conversation.</param>
    private IQueryable<MessageEntity> Messages(FinanceTrackerAiContext context, Guid conversationId) =>
        context.Messages.Where(x => x.UserId == currentUser.UserId && x.ConversationId == conversationId);

    /// <summary>
    /// The place after a conversation's last message.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<int> NextPositionAsync(FinanceTrackerAiContext context, Guid conversationId,
        CancellationToken cancellationToken)
    {
        int? last = await Messages(context, conversationId)
            .MaxAsync(x => (int?)x.Position, cancellationToken);

        if (last is null)
        {
            return 0;
        }

        return last.Value + 1;
    }

    /// <summary>
    /// A message to save.
    /// </summary>
    /// <param name="conversationId">The conversation.</param>
    /// <param name="position">Its place.</param>
    /// <param name="message">The message.</param>
    /// <param name="saidAt">When it was said.</param>
    private MessageEntity Message(Guid conversationId, int position, ChatMessage message, DateTime saidAt) => new()
    {
        UserId = currentUser.UserId,
        ConversationId = conversationId,
        Position = position,
        Content = MessageJson.Write(message),
        SaidAt = saidAt
    };
}
