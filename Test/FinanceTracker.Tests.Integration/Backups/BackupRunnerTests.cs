using System.IO.Compression;
using System.Text;
using System.Text.Json;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Integration.Backups;

/// <summary>
/// A scheduled backup of the AppHost's real Postgres. The machine needn't have Postgres' client tools, pg_dump runs in
/// the same Postgres image the AppHost uses, on the host's network to reach its port.
/// </summary>
public class BackupRunnerTests : IntegrationTestBase
{
    private const string Password = "a long test passphrase";

    private static readonly Guid DocumentId = Guid.Parse("0196b3c4-7d2e-7a10-8f00-123456789abc");
    private static readonly byte[] DocumentContent = "an encrypted document, as kept"u8.ToArray();

    private static readonly PostgresDumper DockerDumper = new("docker",
        ["run", "--rm", "--network", "host", "-e", "PGPASSWORD", "-e", "PGSSLMODE", "postgres:18.7", "pg_dump"]);

    private readonly EncryptionConfiguration _backupKeys = TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2);
    private string _folder = null!;

    [Before(Test)]
    public void CreateFolders()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-backup-it-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_folder, "backups"));
        Directory.CreateDirectory(Path.Combine(_folder, "documents"));
    }

    [After(Test)]
    public void RemoveFolders() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task RunAsync_MakesAnEncryptedZipOfTheDatabaseDocumentsAndKeys()
    {
        // Arrange
        await RegisterUserAsync();
        DocumentFileStore documents = new(new DocumentStorageSettings(Path.Combine(_folder, "documents")));
        await documents.WriteAsync(DocumentId, DocumentContent, CancellationToken);

        // Act
        BackupFile made = await CreateSubject(DockerDumper, documents, keep: 7).RunAsync(CancellationToken);

        // Assert
        await using FileStream file = File.OpenRead(Path.Combine(_folder, "backups", made.Name));
        using ZipArchive zip = new(file, ZipArchiveMode.Read);
        ScheduledBackupManifest manifest = JsonSerializer.Deserialize<ScheduledBackupManifest>(
            Bytes(zip, "manifest.json"), JsonSerializerOptions.Web)!;
        string keys = Encoding.UTF8.GetString(Bytes(zip, "keys.env"));
        byte[] dump = Bytes(zip, "database.dump");

        using (Assert.Multiple())
        {
            await Assert.That(zip.Entries.Select(static x => x.EncryptionMethod).Distinct())
                .IsEquivalentTo([ZipEncryptionMethod.Aes256]);
            await Assert.That(() => zip.GetEntry("database.dump")!.Open("Placeholder-wrong-password"))
                .Throws<InvalidDataException>();

            // pg_dump's custom format starts with its name
            await Assert.That(Encoding.ASCII.GetString(dump, 0, 5)).IsEqualTo("PGDMP");
            await Assert.That(manifest.PostgresVersion).StartsWith("18");
            await Assert.That(manifest.PgDumpVersion).StartsWith("18");
            await Assert.That(manifest.Tables["public.AspNetUsers"]).IsGreaterThan(0);
            await Assert.That(manifest.Documents).IsEqualTo(1);

            await Assert.That(Bytes(zip, $"documents/{DocumentId:N}.document")).IsEquivalentTo(DocumentContent);
            await Assert.That(keys).Contains(
                $"FINTRACK_ENCRYPTION_KEYS={FinTrackAppFixture.EncryptionConfiguration.Format()}");
            await Assert.That(keys).Contains($"FINTRACK_BACKUP_ENCRYPTION_KEYS={_backupKeys.Format()}");
            await Assert.That(keys).Contains("FINTRACK_BACKUP_ENCRYPTION_CURRENT_KEY_ID=2");
            await Assert.That(Directory.GetFiles(Path.Combine(_folder, "backups"))).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task RunAsync_MoreThanKept_RemovesTheOldest()
    {
        // Arrange, an older backup already there
        string older = Path.Combine(_folder, "backups", "fintrack-backup-20200101-030000.zip");
        await File.WriteAllBytesAsync(older, [1], CancellationToken);

        // Act
        await CreateSubject(DockerDumper, keep: 1).RunAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(File.Exists(older)).IsFalse();
            await Assert.That(Directory.GetFiles(Path.Combine(_folder, "backups"))).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task RunAsync_PgDumpOfAnotherVersion_RefusesBeforeWriting()
    {
        // Act & Assert
        await Assert.That(() => CreateSubject(new OtherVersionDumper(), keep: 7).RunAsync(CancellationToken))
            .Throws<BackupFailedException>()
            .WithMessageContaining("same major version");
        await Assert.That(Directory.GetFiles(Path.Combine(_folder, "backups"))).IsEmpty();
    }

    private BackupRunner CreateSubject(IPostgresDumper dumper, IDocumentFileStore? documents = null, int keep = 7)
    {
        BackupStorageSettings storage = new(Path.Combine(_folder, "backups"));
        documents ??= new DocumentFileStore(new DocumentStorageSettings(Path.Combine(_folder, "documents")));

        return new BackupRunner(DbContextFactory, new FixedBackupSettings(new BackupSettings(Password, keep)),
            new BackupFolder(storage, TimeProvider.System), dumper, documents,
            FinTrackAppFixture.EncryptionConfiguration, new BackupKeyring(_backupKeys), TimeProvider.System,
            NullLogger<BackupRunner>.Instance);
    }

    private static byte[] Bytes(ZipArchive zip, string name)
    {
        using Stream entry = zip.GetEntry(name)!.Open(Password);
        using MemoryStream copy = new();
        entry.CopyTo(copy);
        return copy.ToArray();
    }
}
