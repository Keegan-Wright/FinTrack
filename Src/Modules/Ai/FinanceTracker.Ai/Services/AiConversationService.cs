using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Ai.Services;

/// <inheritdoc cref="IAiConversationService"/>
/// <remarks>
/// Works whether or not the user has AI on, so turning it off doesn't leave their conversations out of reach.
/// </remarks>
/// <param name="currentUser">The signed in user.</param>
/// <param name="contextFactory">Makes the contexts it reads and saves through.</param>
public sealed class AiConversationService(ICurrentUser currentUser,
    IDbContextFactory<FinanceTrackerAiContext> contextFactory) : IAiConversationService
{
    /// <inheritdoc/>
    public async Task<List<AiConversationSummary>> GetConversationsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ConversationEntity> conversations = await Own(context).AsNoTracking()
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync(cancellationToken);

        return conversations.ConvertAll(ToSummary);
    }

    /// <inheritdoc/>
    public async Task<AiConversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        ConversationEntity? conversation = await Own(context).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (conversation is null)
        {
            return null;
        }

        List<MessageEntity> messages = await context.Messages.AsNoTracking()
            .Where(x => x.UserId == currentUser.UserId && x.ConversationId == id)
            .OrderBy(x => x.Position)
            .ToListAsync(cancellationToken);

        return new AiConversation
        {
            Id = conversation.Id,
            Title = conversation.Title,
            Think = conversation.Think,
            Exchanges = ChatTurn.From(messages).ConvertAll(static x => x.ToExchange())
        };
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The title is empty or too long.</exception>
    public async Task<bool> RenameConversationAsync(Guid id, RenameAiConversation rename,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rename.Title);
        string title = rename.Title.Trim();

        if (title.Length > RenameAiConversation.TitleMaxLength)
        {
            throw new ArgumentException("The title is too long.", nameof(rename));
        }

        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        ConversationEntity? conversation = await Own(context)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (conversation is null)
        {
            return false;
        }

        conversation.Title = title;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteConversationAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deleted = await Own(context).Where(x => x.Id == id).ExecuteDeleteAsync(cancellationToken);

        return deleted > 0;
    }

    /// <inheritdoc/>
    public async Task DeleteAllConversationsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await Own(context).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// A conversation as it's listed.
    /// </summary>
    /// <param name="conversation">The conversation.</param>
    internal static AiConversationSummary ToSummary(ConversationEntity conversation) => new()
    {
        Id = conversation.Id,
        Title = conversation.Title,
        UpdatedAt = DateTime.SpecifyKind(conversation.UpdatedAt, DateTimeKind.Utc)
    };

    /// <summary>
    /// The user's own conversations.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    private IQueryable<ConversationEntity> Own(FinanceTrackerAiContext context) =>
        context.Conversations.Where(x => x.UserId == currentUser.UserId);
}
