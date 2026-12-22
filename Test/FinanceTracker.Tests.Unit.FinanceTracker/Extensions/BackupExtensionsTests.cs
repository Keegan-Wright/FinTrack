using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Extensions;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Unit.FinanceTracker.Extensions;

public class BackupExtensionsTests
{
    [Test]
    public async Task AddFinTrackBackups_NoFolder_LeavesBackupsOff()
    {
        // Arrange
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();

        // Act
        builder.AddFinTrackBackups();

        // Assert
        await using ServiceProvider services = builder.Services.BuildServiceProvider();

        using (Assert.Multiple())
        {
            await Assert.That(services.GetRequiredService<BackupStorageSettings>().IsEnabled).IsFalse();
            await Assert.That(services.GetService<BackupKeyring>()).IsNull();
            await Assert.That(services.GetServices<IEncryptionKeyRotator>()).IsEmpty();
            await Assert.That(services.GetRequiredService<IBackupService>()).IsTypeOf<DisabledBackupService>();
        }
    }

    [Test]
    public async Task AddFinTrackBackups_FolderWithoutKeyRing_RefusesWithAClearMessage()
    {
        // Arrange
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration[FinTrackEnvironment.BackupPath] = "/backups";

        // Act & Assert
        await Assert.That(() => builder.AddFinTrackBackups())
            .Throws<InvalidOperationException>()
            .WithMessageContaining(FinTrackEnvironment.BackupEncryptionKeys);
    }

    [Test]
    public async Task AddFinTrackBackups_FolderAndKeyRing_UsesTheBackupKeyRing()
    {
        // Arrange, a backup key ring writing with key 2, apart from the column keys
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration[FinTrackEnvironment.BackupPath] = "/backups";

        builder.Configuration[FinTrackEnvironment.BackupEncryptionKeys] =
            TestEncryptionKeys.Serialise(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2));

        builder.Configuration[FinTrackEnvironment.BackupEncryptionCurrentKeyId] = "2";

        // Act
        builder.AddFinTrackBackups();

        // Assert
        await using ServiceProvider services = builder.Services.BuildServiceProvider();

        using (Assert.Multiple())
        {
            await Assert.That(services.GetRequiredService<BackupStorageSettings>().Folder).IsEqualTo("/backups");
            await Assert.That(services.GetRequiredService<IBackupPasswordProtector>().CurrentKeyId).IsEqualTo(2);

            await Assert.That(builder.Services.Single(static x => x.ServiceType == typeof(IEncryptionKeyRotator))
                .ImplementationType).IsEqualTo(typeof(BackupPasswordKeyRotator));
        }
    }
}
