using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Exports;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Ai.Backup;

/// <summary>
/// Puts the user's AI data in their backup, as <c>ai.json</c>.
/// </summary>
/// <param name="currentUser">The signed in user.</param>
/// <param name="contextFactory">Makes the contexts it reads through.</param>
/// <param name="conversationService">Reads their conversations.</param>
public sealed class AiBackupSection(ICurrentUser currentUser,
    IDbContextFactory<FinanceTrackerAiContext> contextFactory, IAiConversationService conversationService)
    : IBackupSection
{
    /// <inheritdoc/>
    public string FileName => "ai.json";

    /// <inheritdoc/>
    public async Task<BackupSectionData> ReadAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        AiUserSetting? setting = await context.UserSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == currentUser.UserId, cancellationToken);


        List<AiConversation> conversations = [];

        foreach (AiConversationSummary summary in
                 await conversationService.GetConversationsAsync(cancellationToken))
        {
            if (await conversationService.GetConversationAsync(summary.Id, cancellationToken) is { } conversation)
            {
                conversations.Add(conversation);
            }
        }

        AiBackup backup = new(setting?.OptedIn == true, setting?.Model, conversations);

        return new BackupSectionData(backup, Records: 1 + conversations.Count);
    }
}
