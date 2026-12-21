using System.Collections.Specialized;
using System.IO.Compression;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Integration.Backups;

/// <summary>
/// The weekly check of a real backup of the AppHost's Postgres, with pg_dump and pg_restore from
/// <see cref="PostgresInDocker"/>. The scheduler has no backup job, as when backups are paused, so only what's in the
/// backup is checked.
/// </summary>
public class BackupCheckerTests : IntegrationTestBase
{
    private const string Password = "a long test passphrase";

    private readonly EncryptionConfiguration _backupKeys = TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2);
    private string _folder = null!;
    private ServiceProvider _quartz = null!;

    [Before(Test)]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-check-it-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_folder, "backups"));
        Directory.CreateDirectory(Path.Combine(_folder, "documents"));
        ServiceCollection services = new();
        services.AddLogging();

        services.AddQuartz(new NameValueCollection { ["quartz.scheduler.instanceName"] = $"check-{Guid.NewGuid():N}" },
            static _ => { });

        _quartz = services.BuildServiceProvider();
    }

    [After(Test)]
    public async Task TearDownAsync()
    {
        await _quartz.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task CheckAsync_ARealBackup_Passes()
    {
        // Arrange
        BackupFile made = await CreateRunner().RunAsync(CancellationToken);

        // Act
        BackupCheckResult result = await CreateChecker().CheckAsync(CancellationToken);

        // Assert
        await Assert.That(result).IsEqualTo(BackupCheckResult.Passed(made.Name));
    }

    [Test]
    public async Task CheckAsync_DumpPgRestoreCantRead_FailsWithWhatItSaid()
    {
        // Arrange, a real backup whose dump is swapped for something that isn't one, encrypted as the rest
        BackupFile made = await CreateRunner().RunAsync(CancellationToken);
        await ReplaceDumpAsync(Path.Combine(_folder, "backups", made.Name), "not a dump at all"u8.ToArray());

        // Act
        BackupCheckResult result = await CreateChecker().CheckAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Outcome).IsEqualTo(BackupCheckOutcome.Failed);
            await Assert.That(result.Problem).StartsWith("pg_restore couldn't read the dump");
        }
    }

    private BackupRunner CreateRunner() =>
        new(DbContextFactory, new FixedBackupSettings(new BackupSettings(Password, 7)), Folder(),
            PostgresInDocker.Client, Documents(), FinTrackAppFixture.EncryptionConfiguration,
            new BackupKeyring(_backupKeys), TestMetrics.Unobserved, TimeProvider.System,
            NullLogger<BackupRunner>.Instance);

    private BackupChecker CreateChecker() =>
        new(new FixedBackupSettings(new BackupSettings(Password, 7)), Folder(), PostgresInDocker.Client,
            FinTrackAppFixture.EncryptionConfiguration, new BackupKeyring(_backupKeys),
            _quartz.GetRequiredService<ISchedulerFactory>(),
            TimeProvider.System, NullLogger<BackupChecker>.Instance);

    private BackupFolder Folder() =>
        new(new BackupStorageSettings(Path.Combine(_folder, "backups")), TimeProvider.System);

    private DocumentFileStore Documents() =>
        new(new DocumentStorageSettings(Path.Combine(_folder, "documents")));

    /// <summary>
    /// Writes the backup again with <paramref name="dump"/> in place of its dump, everything else as it was.
    /// </summary>
    private async Task ReplaceDumpAsync(string path, byte[] dump)
    {
        Dictionary<string, byte[]> entries = [];

        await using (FileStream original = File.OpenRead(path))

        using (ZipArchive zip = new(original, ZipArchiveMode.Read))
        {
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                await using Stream stream = entry.Open(Password);
                using MemoryStream copy = new();
                await stream.CopyToAsync(copy, CancellationToken);
                entries[entry.FullName] = copy.ToArray();
            }
        }

        entries["database.dump"] = dump;
        await using FileStream file = File.Create(path);

        await using ZipArchive rewritten = await ZipArchive.CreateAsync(file, ZipArchiveMode.Create, leaveOpen: false,
            entryNameEncoding: null, CancellationToken);

        foreach ((string name, byte[] content) in entries)
        {
            await using Stream stream = await rewritten
                .CreateEntry(name, CompressionLevel.Optimal, Password, ZipEncryptionMethod.Aes256)
                .OpenAsync(CancellationToken);

            await stream.WriteAsync(content, CancellationToken);
        }
    }
}
