using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupPasswordKeyRotatorTests : InfrastructureTestBase
{
    private const string Password = "correct horse battery staple";

    private readonly BackupPasswordProtector _underKey1 = new(new BackupKeyring(TestEncryptionKeys.Keyring()));

    private readonly BackupPasswordProtector _underKey2 =
        new(new BackupKeyring(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2)));

    [Test]
    public async Task RotateAsync_NothingSaved_DoesNothing()
    {
        // Act
        int rotated = await CreateSubject(_underKey2).RotateAsync(CancellationToken);

        // Assert
        await Assert.That(rotated).IsEqualTo(0);
    }

    [Test]
    public async Task RotateAsync_UnderAnOlderKey_WritesThePasswordAndTagUnderTheCurrentOne()
    {
        // Arrange
        await CreateStore(_underKey1).SavePasswordAsync(Password, CancellationToken);

        // Act
        int rotated = await CreateSubject(_underKey2).RotateAsync(CancellationToken);

        // Assert
        StoredBackupSettings stored = await LoadAsync();
        using (Assert.Multiple())
        {
            await Assert.That(rotated).IsEqualTo(1);
            await Assert.That(_underKey2.KeyIdOf(stored.Password)).IsEqualTo(2);
            await Assert.That(_underKey2.KeyIdOf(stored.Tag)).IsEqualTo(2);
            await Assert.That(await CreateStore(_underKey2).GetPasswordAsync(CancellationToken)).IsEqualTo(Password);
        }
    }

    [Test]
    public async Task RotateAsync_UnderTheCurrentKey_LeavesItAlone()
    {
        // Arrange
        await CreateStore(_underKey2).SavePasswordAsync(Password, CancellationToken);
        StoredBackupSettings before = await LoadAsync();

        // Act
        int rotated = await CreateSubject(_underKey2).RotateAsync(CancellationToken);

        // Assert
        StoredBackupSettings after = await LoadAsync();
        using (Assert.Multiple())
        {
            await Assert.That(rotated).IsEqualTo(0);
            await Assert.That(after.Password).IsEqualTo(before.Password);
        }
    }

    [Test]
    public async Task RotateAsync_TagDoesntMatch_LeavesItForTheStoreToRefuse()
    {
        // Arrange, the password swapped outside the app while it was under the old key
        await CreateStore(_underKey1).SavePasswordAsync(Password, CancellationToken);
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            StoredBackupSettings stored = await context.BackupSettings.SingleAsync(CancellationToken);
            stored.Password = _underKey1.Protect("an attacker's own password", stored.Id);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        int rotated = await CreateSubject(_underKey2).RotateAsync(CancellationToken);

        // Assert, not tagged again under the new key, which would make it look untouched
        using (Assert.Multiple())
        {
            await Assert.That(rotated).IsEqualTo(0);
            await Assert.That(_underKey2.KeyIdOf((await LoadAsync()).Tag)).IsEqualTo(1);
            await Assert.That(() => CreateStore(_underKey2).GetPasswordAsync(CancellationToken))
                .Throws<BackupSettingsTamperedException>();
        }
    }

    private BackupPasswordKeyRotator CreateSubject(IBackupPasswordProtector protector) =>
        new(DbContextFactory, protector, NullLogger<BackupPasswordKeyRotator>.Instance);

    private BackupPasswordStore CreateStore(IBackupPasswordProtector protector) =>
        new(DbContextFactory, protector, TimeProvider.System);

    private async Task<StoredBackupSettings> LoadAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        return await context.BackupSettings.AsNoTracking().SingleAsync(CancellationToken);
    }
}
