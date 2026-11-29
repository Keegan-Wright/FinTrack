using FinanceTracker.Ai.Backup;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Infrastructure.Common.Exports;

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

        AiBackupSection section = new(CurrentUser, ContextFactory);

        // Act
        BackupSectionData data = await section.ReadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(data.Data).IsEqualTo(new AiBackup(OptedIn: true, Model: "qwen3:8b"));
            await Assert.That(data.Records).IsEqualTo(1);
            await Assert.That(section.FileName).IsEqualTo("ai.json");
        }
    }

    [Test]
    public async Task ReadAsync_NothingSaved_IsOff()
    {
        // Act
        BackupSectionData data = await new AiBackupSection(CurrentUser, ContextFactory).ReadAsync(CancellationToken);

        // Assert
        await Assert.That(data.Data).IsEqualTo(new AiBackup(OptedIn: false, Model: null));
    }
}
