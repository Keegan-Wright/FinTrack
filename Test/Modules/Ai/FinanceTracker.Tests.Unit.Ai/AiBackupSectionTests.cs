using FinanceTracker.Ai.Backup;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Services;
using FinanceTracker.Infrastructure.Common.Exports;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiBackupSectionTests : AiServiceTestBase
{
    [Test]
    public async Task ReadAsync_GivesTheUsersOptInAndModel()
    {
        // Arrange
        await using (FinanceTrackerAiContext context = ContextFactory.CreateDbContext())
        {
            context.UserSettings.Add(new AiUserSetting
            {
                UserId = CurrentUser.UserId, OptedIn = true, Model = "qwen3:8b"
            });

            context.UserSettings.Add(new AiUserSetting { UserId = Guid.NewGuid(), Model = "someone-elses" });
            await context.SaveChangesAsync(CancellationToken);
        }

        AiBackupSection section = Section();

        // Act
        BackupSectionData data = await section.ReadAsync(CancellationToken);

        // Assert
        AiBackup backup = (AiBackup)data.Data;

        using (Assert.Multiple())
        {
            await Assert.That(backup.OptedIn).IsTrue();
            await Assert.That(backup.Model).IsEqualTo("qwen3:8b");
            await Assert.That(data.Records).IsEqualTo(1);
            await Assert.That(section.FileName).IsEqualTo("ai.json");
        }
    }

    [Test]
    public async Task ReadAsync_NothingSaved_IsOff()
    {
        // Act
        BackupSectionData data = await Section().ReadAsync(CancellationToken);

        // Assert
        AiBackup backup = (AiBackup)data.Data;

        using (Assert.Multiple())
        {
            await Assert.That(backup.OptedIn).IsFalse();
            await Assert.That(backup.Model).IsNull();
            await Assert.That(backup.Conversations).IsEmpty();
        }
    }

    [Test]
    public async Task ReadAsync_GivesTheUsersConversationsOnly()
    {
        // Arrange
        ConversationService conversationService = new(CurrentUser, ContextFactory, TimeProvider.System);
        Guid me = CurrentUser.UserId;

        await conversationService.SaveQuestionAsync(null, new ChatMessage(ChatRole.User, "Mine?"), think: false,
            CancellationToken);

        CurrentUser.UserId = Guid.NewGuid();

        await conversationService.SaveQuestionAsync(null, new ChatMessage(ChatRole.User, "Theirs?"), think: false,
            CancellationToken);

        CurrentUser.UserId = me;

        // Act
        BackupSectionData data = await Section().ReadAsync(CancellationToken);

        // Assert
        AiConversation conversation = ((AiBackup)data.Data).Conversations.Single();

        using (Assert.Multiple())
        {
            await Assert.That(conversation.Exchanges.Single().Question).IsEqualTo("Mine?");
            await Assert.That(data.Records).IsEqualTo(2);
        }
    }

    private AiBackupSection Section() =>
        new(CurrentUser, ContextFactory, new AiConversationService(CurrentUser, ContextFactory));
}
