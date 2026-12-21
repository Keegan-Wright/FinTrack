using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupFolderTests : UnitTestBase
{
    private string _folder = null!;
    private BackupFolder _subject = null!;

    [Before(Test)]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-backup-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);

        _subject = new BackupFolder(new BackupStorageSettings(_folder), new FixedTimeProvider(DateTime.UtcNow,
            TimeZoneInfo.Utc));
    }

    [After(Test)]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task PathsFor_NamesItByWhenItWasMadeInUtc()
    {
        // Act
        BackupPaths paths = _subject.PathsFor(new DateTime(2026, 12, 11, 3, 0, 5, DateTimeKind.Utc));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Path.GetFileName(paths.Finished)).IsEqualTo("fintrack-backup-20261211-030005.zip");
            await Assert.That(paths.Unfinished).IsEqualTo(paths.Finished + ".unfinished");
        }
    }

    [Test]
    public async Task List_NewestFirst_OnlyBackups()
    {
        // Arrange, two backups, an unfinished one and someone else's file
        Write("fintrack-backup-20261210-030000.zip", 10);
        Write("fintrack-backup-20261211-030000.zip", 20);
        Write("fintrack-backup-20261212-030000.zip.unfinished", 5);
        Write("notes.txt", 1);

        // Act
        IReadOnlyList<BackupFile> backups = _subject.List();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(backups.Select(static x => x.Name)).IsEquivalentTo(
                ["fintrack-backup-20261211-030000.zip", "fintrack-backup-20261210-030000.zip"]);

            await Assert.That(backups[0].Created).IsEqualTo(new DateTime(2026, 12, 11, 3, 0, 0));
            await Assert.That(backups[0].Size).IsEqualTo(20);
        }
    }

    [Test]
    public async Task List_FolderNotMadeYet_IsEmpty()
    {
        // Arrange
        BackupFolder missing = new(new BackupStorageSettings(Path.Combine(_folder, "not-yet")), TimeProvider.System);

        // Act & Assert
        await Assert.That(missing.List()).IsEmpty();
    }

    [Test]
    public async Task RemoveOldest_KeepsTheNewest()
    {
        // Arrange
        Write("fintrack-backup-20261209-030000.zip", 1);
        Write("fintrack-backup-20261210-030000.zip", 1);
        Write("fintrack-backup-20261211-030000.zip", 1);
        Write("notes.txt", 1);

        // Act
        int removed = _subject.RemoveOldest(2);

        // Assert, anything that isn't a backup is left be
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsEqualTo(1);
            await Assert.That(File.Exists(Path.Combine(_folder, "fintrack-backup-20261209-030000.zip"))).IsFalse();
            await Assert.That(_subject.List()).Count().IsEqualTo(2);
            await Assert.That(File.Exists(Path.Combine(_folder, "notes.txt"))).IsTrue();
        }
    }

    [Test]
    public async Task RemoveUnfinished_RemovesOnlyUnfinishedBackups()
    {
        // Arrange
        Write("fintrack-backup-20261211-030000.zip", 1);
        Write("fintrack-backup-20261212-030000.zip.unfinished", 1);

        // Act
        int removed = _subject.RemoveUnfinished();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsEqualTo(1);

            await Assert.That(Directory.GetFiles(_folder).Select(static x => Path.GetFileName(x)!))
                .IsEquivalentTo(["fintrack-backup-20261211-030000.zip"]);
        }
    }

    [Test]
    public async Task Constructor_BackupsOff_Throws()
    {
        // Act & Assert
        await Assert.That(() => new BackupFolder(BackupStorageSettings.From(null), TimeProvider.System))
            .Throws<InvalidOperationException>();
    }

    private void Write(string name, int size) => File.WriteAllBytes(Path.Combine(_folder, name), new byte[size]);
}
