using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

/// <summary>
/// The weekly check, against backups written here as the runner writes them, with pg_restore's answer faked. The real
/// pg_restore is in the integration tests.
/// </summary>
public class BackupCheckerTests : UnitTestBase
{
    private const string Password = "a long placeholder passphrase";
    private const string DocumentName = "documents/0196b3c47d2e7a108f00123456789abc.document";

    private static readonly DateTime Now = new(2026, 12, 13, 5, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MadeThisMorning = new(2026, 12, 13, 3, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Daily = TimeSpan.FromDays(1);

    private readonly EncryptionConfiguration _columnKeys = TestEncryptionKeys.Keyring();
    private readonly EncryptionConfiguration _backupKeys = TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2);
    private readonly IBackupSettingsService _settings = Substitute.For<IBackupSettingsService>();
    private readonly IPostgresClient _postgresClient = Substitute.For<IPostgresClient>();
    private readonly ITrigger _trigger = Substitute.For<ITrigger>();
    private readonly IScheduler _scheduler = Substitute.For<IScheduler>();
    private string _folder = null!;

    [Before(Test)]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-check-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);

        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(new BackupSettings(Password, 7));
        _postgresClient.ListAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(42);
        GivenTheJob(hasRun: true, Daily);
    }

    [After(Test)]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task CheckAsync_SoundBackup_Passes()
    {
        // Arrange
        string name = await WriteBackupAsync(MadeThisMorning);

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result).IsEqualTo(BackupCheckResult.Passed(name));
            await _postgresClient.Received(1).ListAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task CheckAsync_OnlyTheNewestIsChecked()
    {
        // Arrange, an older one that's broken
        await WriteBackupAsync(MadeThisMorning.AddDays(-1), password: "Placeholder-other-password");
        string newest = await WriteBackupAsync(MadeThisMorning);

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await Assert.That(result).IsEqualTo(BackupCheckResult.Passed(newest));
    }

    [Test]
    public async Task CheckAsync_NoPasswordSaved_Fails()
    {
        // Arrange
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns((BackupSettings?)null);

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "No backup password is saved");
    }

    [Test]
    public async Task CheckAsync_SettingsChangedOutsideTheApp_Fails()
    {
        // Arrange
        _settings.GetAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new BackupSettingsTamperedException());

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "changed outside FinTrack");
    }

    [Test]
    public async Task CheckAsync_NoBackupsAndTheJobHasntRun_HasNothingToCheck()
    {
        // Arrange, backups only just turned on
        GivenTheJob(hasRun: false, Daily);

        // Act & Assert
        await Assert.That(await CreateSubject().CheckAsync(CancellationToken))
            .IsEqualTo(BackupCheckResult.NothingToCheck);
    }

    [Test]
    public async Task CheckAsync_NoBackupsThoughTheJobHasRun_Fails()
    {
        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "No backups have been made");
    }

    [Test]
    public async Task CheckAsync_NewestOlderThanTheScheduleAllows_Fails()
    {
        // Arrange, daily backups, the newest from three days ago
        await WriteBackupAsync(MadeThisMorning.AddDays(-3));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "older than the schedule allows");
    }

    [Test]
    public async Task CheckAsync_OldButBackupsArePaused_StillChecksIt()
    {
        // Arrange
        string name = await WriteBackupAsync(MadeThisMorning.AddDays(-30));
        _scheduler.GetTriggerState(Arg.Any<TriggerKey>(), Arg.Any<CancellationToken>()).Returns(TriggerState.Paused);

        // Act & Assert
        await Assert.That(await CreateSubject().CheckAsync(CancellationToken))
            .IsEqualTo(BackupCheckResult.Passed(name));
    }

    [Test]
    public async Task CheckAsync_WrongPassword_Fails()
    {
        // Arrange, e.g. the password was changed and an old backup kept
        await WriteBackupAsync(MadeThisMorning, password: "Placeholder-other-password");

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "couldn't be opened with the saved password, or it's damaged");
    }

    [Test]
    public async Task CheckAsync_FileChangedOnDisk_Fails()
    {
        // Arrange, a byte of the dump's encrypted data flipped, as a failing disk might
        string name = await WriteBackupAsync(MadeThisMorning);
        string path = Path.Combine(_folder, name);
        byte[] bytes = await File.ReadAllBytesAsync(path, CancellationToken);
        bytes[EncryptedDataOffset(bytes, "database.dump") + 20] ^= 0xFF;
        await File.WriteAllBytesAsync(path, bytes, CancellationToken);

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "couldn't be opened with the saved password, or it's damaged");
    }

    [Test]
    public async Task CheckAsync_PgRestoreCantReadTheDump_FailsWithWhatItSaid()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning);

        _postgresClient.ListAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new BackupFailedException(
                "pg_restore couldn't read the dump, exit code 1: input file is too short"));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "input file is too short");
    }

    [Test]
    public async Task CheckAsync_KeysMissing_Fails()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning, change: static entries => entries.Remove("keys.env"));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "has no keys.env");
    }

    [Test]
    public async Task CheckAsync_ColumnKeyLeftOut_Fails()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning, change: entries => entries["keys.env"] = KeysFile(
            columnKeys: null, _backupKeys));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "column encryption keys");
    }

    [Test]
    public async Task CheckAsync_KeysFromAnotherKeyRing_Fails()
    {
        // Arrange, the same key id, a different key, e.g. from another server
        EncryptionConfiguration another = new()
        {
            Keys = new Dictionary<int, byte[]> { [1] = RandomNumberGenerator.GetBytes(32) }, CurrentKeyId = 1
        };

        await WriteBackupAsync(MadeThisMorning,
            change: entries => entries["keys.env"] = KeysFile(another, _backupKeys));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "aren't this server's");
    }

    [Test]
    public async Task CheckAsync_ServerAddedAKeySince_Passes()
    {
        // Arrange, the backup made before key 2 was added to the column key ring
        string name = await WriteBackupAsync(MadeThisMorning);
        EncryptionConfiguration rotated = TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2);

        // Act & Assert
        await Assert.That(await CreateSubject(columnKeys: rotated).CheckAsync(CancellationToken))
            .IsEqualTo(BackupCheckResult.Passed(name));
    }

    [Test]
    public async Task CheckAsync_DocumentsDontMatchTheManifest_Fails()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning, change: static entries => entries.Remove(DocumentName));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "holds 0 documents but its manifest says 1");
    }

    [Test]
    public async Task CheckAsync_ManifestFromTheFuture_Fails()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning, change: static entries => entries["manifest.json"] =
            Manifest(Now.AddDays(1), documents: 1));

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "made in the future");
    }

    [Test]
    public async Task CheckAsync_AFileNotEncrypted_Fails()
    {
        // Arrange
        await WriteBackupAsync(MadeThisMorning, unencrypted: "notes.txt");

        // Act
        BackupCheckResult result = await CreateSubject().CheckAsync(CancellationToken);

        // Assert
        await AssertFailedAsync(result, "notes.txt");
    }

    private BackupChecker CreateSubject(EncryptionConfiguration? columnKeys = null)
    {
        ISchedulerFactory schedulerFactory = Substitute.For<ISchedulerFactory>();
        schedulerFactory.GetScheduler(Arg.Any<CancellationToken>()).Returns(_scheduler);

        FixedTimeProvider timeProvider = new(Now, TimeZoneInfo.Utc);

        return new BackupChecker(_settings, new BackupFolder(new BackupStorageSettings(_folder), timeProvider),
            _postgresClient, columnKeys ?? _columnKeys, new BackupKeyring(_backupKeys), schedulerFactory,
            timeProvider, new CapturingLogger<BackupChecker>());
    }

    private void GivenTheJob(bool hasRun, TimeSpan interval)
    {
        DateTimeOffset next = new(MadeThisMorning.AddDays(1));
        _trigger.PreviousFireTimeUtc.Returns(hasRun ? new DateTimeOffset(MadeThisMorning) : null);
        _trigger.NextFireTimeUtc.Returns(next);
        _trigger.GetFireTimeAfter(next).Returns(next + interval);
        _scheduler.GetTrigger(JobSchedules.KeyFor(JobNames.Backup), Arg.Any<CancellationToken>()).Returns(_trigger);
        _scheduler.GetTriggerState(Arg.Any<TriggerKey>(), Arg.Any<CancellationToken>()).Returns(TriggerState.Normal);
    }

    /// <summary>
    /// A backup in the folder as the runner writes one, the entries changed first when asked.
    /// </summary>
    private async Task<string> WriteBackupAsync(DateTime madeAt, string password = Password,
        Action<Dictionary<string, byte[]>>? change = null, string? unencrypted = null)
    {
        Dictionary<string, byte[]> entries = new(StringComparer.Ordinal)
        {
            ["keys.env"] = KeysFile(_columnKeys, _backupKeys),
            [DocumentName] = "an encrypted document, as kept"u8.ToArray(),
            ["database.dump"] = "PGDMP placeholder dump"u8.ToArray(),
            ["manifest.json"] = Manifest(madeAt, documents: 1)
        };
        change?.Invoke(entries);

        string name = $"fintrack-backup-{madeAt:yyyyMMdd-HHmmss}.zip";
        await using FileStream file = File.Create(Path.Combine(_folder, name));

        await using ZipArchive zip = await ZipArchive.CreateAsync(file, ZipArchiveMode.Create, leaveOpen: false,
            entryNameEncoding: null, CancellationToken);

        foreach ((string entryName, byte[] content) in entries)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName, CompressionLevel.Optimal, password,
                ZipEncryptionMethod.Aes256);

            await using Stream stream = await entry.OpenAsync(CancellationToken);
            await stream.WriteAsync(content, CancellationToken);
        }

        if (unencrypted is not null)
        {
            await using Stream stream = await zip.CreateEntry(unencrypted).OpenAsync(CancellationToken);
            await stream.WriteAsync("plain"u8.ToArray(), CancellationToken);
        }

        return name;
    }

    /// <summary>
    /// Where an entry's data starts, after its local header. For AES that's its salt, password check, the encrypted
    /// bytes, then the tag over them.
    /// </summary>
    private static int EncryptedDataOffset(byte[] zip, string entryName)
    {
        int nameAt = zip.AsSpan().IndexOf(Encoding.UTF8.GetBytes(entryName));
        int header = nameAt - 30;
        int nameLength = BitConverter.ToUInt16(zip, header + 26);
        int extraLength = BitConverter.ToUInt16(zip, header + 28);

        return header + 30 + nameLength + extraLength;
    }

    private static byte[] Manifest(DateTime created, int documents) => JsonSerializer.SerializeToUtf8Bytes(
        new ScheduledBackupManifest
        {
            Created = created,
            AppVersion = "1.0.0",
            PostgresVersion = "18.7",
            PgDumpVersion = "18.7",
            Documents = documents,
            Tables = new Dictionary<string, long> { ["public.AspNetUsers"] = 1 }
        }, JsonSerializerOptions.Web);

    private static byte[] KeysFile(EncryptionConfiguration? columnKeys, EncryptionConfiguration backupKeys)
    {
        StringBuilder keys = new();
        keys.AppendLine("# The keys this backup's database needs");

        if (columnKeys is not null)
        {
            keys.AppendLine(CultureInfo.InvariantCulture, $"FINTRACK_ENCRYPTION_KEYS={columnKeys.Format()}");

            keys.AppendLine(CultureInfo.InvariantCulture,
                $"FINTRACK_ENCRYPTION_CURRENT_KEY_ID={columnKeys.CurrentKeyId}");
        }

        keys.AppendLine(CultureInfo.InvariantCulture, $"FINTRACK_BACKUP_ENCRYPTION_KEYS={backupKeys.Format()}");

        keys.AppendLine(CultureInfo.InvariantCulture,
            $"FINTRACK_BACKUP_ENCRYPTION_CURRENT_KEY_ID={backupKeys.CurrentKeyId}");

        return Encoding.UTF8.GetBytes(keys.ToString());
    }

    private static async Task AssertFailedAsync(BackupCheckResult result, string problem)
    {
        using (Assert.Multiple())
        {
            await Assert.That(result.Outcome).IsEqualTo(BackupCheckOutcome.Failed);
            await Assert.That(result.Problem).Contains(problem);
        }
    }
}
