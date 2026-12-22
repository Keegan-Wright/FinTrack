using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupSettingsServiceTests : InfrastructureTestBase
{
    private const string Password = "correct horse battery staple";

    private static readonly DateTime Now = new(2026, 12, 11, 9, 30, 0, DateTimeKind.Utc);

    private readonly BackupPasswordProtector _protector = new(new BackupKeyring(TestEncryptionKeys.Keyring()));

    [Test]
    public async Task GetAsync_NoneSaved_IsNull()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(await subject.GetAsync(CancellationToken)).IsNull();
            await Assert.That(await subject.GetSummaryAsync(CancellationToken)).IsNull();
        }
    }

    [Test]
    public async Task SaveAsync_ThenGet_GivesThemBack()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();

        // Act
        await subject.SaveAsync(Password, 14, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await subject.GetAsync(CancellationToken)).IsEqualTo(new BackupSettings(Password, 14));

            await Assert.That(await subject.GetSummaryAsync(CancellationToken))
                .IsEqualTo(new BackupSettingsSummary(14, HasPassword: true));
        }
    }

    [Test]
    public async Task SaveAsync_StoresThePasswordEncryptedAndTheRowTagged()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();

        // Act
        await subject.SaveAsync(Password, 7, CancellationToken);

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
    public async Task SaveAsync_FirstTimeWithoutAPassword_Throws()
    {
        // Act & Assert
        await Assert.That(() => CreateSubject().SaveAsync(null, 7, CancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SaveAsync_WithoutAPassword_KeepsTheSavedOne()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);

        // Act
        await subject.SaveAsync(null, 30, CancellationToken);

        // Assert
        await Assert.That(await subject.GetAsync(CancellationToken)).IsEqualTo(new BackupSettings(Password, 30));
    }

    [Test]
    public async Task SaveAsync_Again_ReplacesTheOneRow()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);

        // Act
        await subject.SaveAsync("a different long passphrase", 7, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(await context.BackupSettings.CountAsync(CancellationToken)).IsEqualTo(1);

            await Assert.That((await subject.GetAsync(CancellationToken))!.Password)
                .IsEqualTo("a different long passphrase");
        }
    }

    [Test]
    public async Task GetAsync_PasswordSwappedOutsideTheApp_Throws()
    {
        // Arrange, a password encrypted with the right key written over the saved one, its tag left as it was
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);
        await UpdateAsync(x => x.Password = _protector.Protect("an attacker's own password", x.Id));

        // Act & Assert
        await Assert.That(() => subject.GetAsync(CancellationToken)).Throws<BackupSettingsTamperedException>();
    }

    [Test]
    public async Task GetSummaryAsync_KeepChangedOutsideTheApp_Throws()
    {
        // Arrange, e.g. set to 1 so the next backup removes all but itself
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);
        await UpdateAsync(x => x.Keep = 1);

        // Act & Assert
        await Assert.That(() => subject.GetSummaryAsync(CancellationToken))
            .Throws<BackupSettingsTamperedException>();
    }

    [Test]
    public async Task GetAsync_TagRemoved_Throws()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);
        await UpdateAsync(x => x.Tag = string.Empty);

        // Act & Assert
        await Assert.That(() => subject.GetAsync(CancellationToken)).Throws<BackupSettingsTamperedException>();
    }

    [Test]
    public async Task SaveAsync_TamperedWithoutAPassword_Throws()
    {
        // Arrange, tagging the change would make the tampered row look genuine
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);
        await UpdateAsync(x => x.Keep = 1);

        // Act & Assert
        await Assert.That(() => subject.SaveAsync(null, 7, CancellationToken))
            .Throws<BackupSettingsTamperedException>();
    }

    [Test]
    public async Task SaveAsync_TamperedWithANewPassword_PutsItRight()
    {
        // Arrange
        BackupSettingsService subject = CreateSubject();
        await subject.SaveAsync(Password, 7, CancellationToken);
        await UpdateAsync(x => x.Keep = 1);

        // Act
        await subject.SaveAsync("a fresh long passphrase", 7, CancellationToken);

        // Assert
        await Assert.That(await subject.GetAsync(CancellationToken))
            .IsEqualTo(new BackupSettings("a fresh long passphrase", 7));
    }

    private BackupSettingsService CreateSubject() => new(DbContextFactory, _protector, new FixedTimeProvider(Now));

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
