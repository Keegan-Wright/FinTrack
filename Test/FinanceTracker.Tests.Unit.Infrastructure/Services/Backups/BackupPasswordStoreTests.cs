using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupPasswordStoreTests : InfrastructureTestBase
{
    private const string Password = "correct horse battery staple";

    private static readonly DateTime Now = new(2026, 12, 11, 9, 30, 0, DateTimeKind.Utc);

    private readonly BackupPasswordProtector _protector = new(new BackupKeyring(TestEncryptionKeys.Keyring()));

    [Test]
    public async Task GetPasswordAsync_NoneSaved_IsNull()
    {
        // Arrange
        BackupPasswordStore subject = CreateSubject();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(await subject.GetPasswordAsync(CancellationToken)).IsNull();
            await Assert.That(await subject.HasPasswordAsync(CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task SavePasswordAsync_ThenGet_GivesItBack()
    {
        // Arrange
        BackupPasswordStore subject = CreateSubject();

        // Act
        await subject.SavePasswordAsync(Password, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await subject.GetPasswordAsync(CancellationToken)).IsEqualTo(Password);
            await Assert.That(await subject.HasPasswordAsync(CancellationToken)).IsTrue();
        }
    }

    [Test]
    public async Task SavePasswordAsync_StoresItEncryptedAndTagged()
    {
        // Arrange
        BackupPasswordStore subject = CreateSubject();

        // Act
        await subject.SavePasswordAsync(Password, CancellationToken);

        // Assert
        StoredBackupSettings stored = await LoadAsync();
        using (Assert.Multiple())
        {
            await Assert.That(stored.Password).DoesNotContain("horse");
            await Assert.That(_protector.Unprotect(stored.Password, StoredBackupSettings.OnlyId)).IsEqualTo(Password);
            await Assert.That(_protector.IsTagValid(stored.Tag, stored.TagContent())).IsTrue();
            await Assert.That(stored.Updated).IsEqualTo(Now);
        }
    }

    [Test]
    public async Task SavePasswordAsync_Again_ReplacesTheOneRow()
    {
        // Arrange
        BackupPasswordStore subject = CreateSubject();
        await subject.SavePasswordAsync(Password, CancellationToken);

        // Act
        await subject.SavePasswordAsync("a different long passphrase", CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(await context.BackupSettings.CountAsync(CancellationToken)).IsEqualTo(1);
            await Assert.That(await subject.GetPasswordAsync(CancellationToken))
                .IsEqualTo("a different long passphrase");
        }
    }

    [Test]
    public async Task GetPasswordAsync_PasswordSwappedOutsideTheApp_Throws()
    {
        // Arrange, a password encrypted with the right key written over the saved one, its tag left as it was
        BackupPasswordStore subject = CreateSubject();
        await subject.SavePasswordAsync(Password, CancellationToken);
        await UpdateAsync(x => x.Password = _protector.Protect("an attacker's own password", x.Id));

        // Act & Assert
        await Assert.That(() => subject.GetPasswordAsync(CancellationToken))
            .Throws<BackupSettingsTamperedException>();
    }

    [Test]
    public async Task GetPasswordAsync_TagRemoved_Throws()
    {
        // Arrange
        BackupPasswordStore subject = CreateSubject();
        await subject.SavePasswordAsync(Password, CancellationToken);
        await UpdateAsync(x => x.Tag = string.Empty);

        // Act & Assert
        await Assert.That(() => subject.GetPasswordAsync(CancellationToken))
            .Throws<BackupSettingsTamperedException>();
    }

    private BackupPasswordStore CreateSubject() => new(DbContextFactory, _protector, new FixedTimeProvider(Now));

    private async Task<StoredBackupSettings> LoadAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        return await context.BackupSettings.AsNoTracking().SingleAsync(CancellationToken);
    }

    private async Task UpdateAsync(Action<StoredBackupSettings> change)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        StoredBackupSettings stored = await context.BackupSettings.SingleAsync(CancellationToken);
        change(stored);
        await context.SaveChangesAsync(CancellationToken);
    }
}
