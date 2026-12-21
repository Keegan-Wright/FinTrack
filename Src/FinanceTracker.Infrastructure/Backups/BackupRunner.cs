using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Exports;
using FinanceTracker.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupRunner"/>. One AES-256 zip under the saved password holding <c>keys.env</c> with the column and
/// backup key rings, the documents' files under <c>documents/</c> as they're kept, encrypted, <c>database.dump</c>,
/// pg_dump's custom format of the whole database, and <c>manifest.json</c>. The rows are counted and dumped in one
/// snapshot, so the manifest matches the dump. The dump streams straight into the zip, never written out plain. Each
/// attempt's time, and the backup made, go to <see cref="FinTrackMetrics"/>.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it needs the backup key ring, only configured when backups are turned on.
/// </remarks>
public sealed class BackupRunner : IBackupRunner
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static readonly string AppVersion =
        typeof(BackupRunner).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";

    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly IBackupSettingsService _backupSettingsService;
    private readonly IBackupFolder _backupFolder;
    private readonly IPostgresClient _postgresClient;
    private readonly IDocumentFileStore _documentFileStore;
    private readonly EncryptionConfiguration _encryptionConfiguration;
    private readonly BackupKeyring _backupKeyring;
    private readonly FinTrackMetrics _metrics;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BackupRunner> _logger;

    /// <param name="financeTrackerContextFactory">Gives the database's connection string.</param>
    /// <param name="backupSettingsService">The saved password and how many are kept.</param>
    /// <param name="backupFolder">Where backups go.</param>
    /// <param name="postgresClient">Runs pg_dump.</param>
    /// <param name="documentFileStore">The documents' files.</param>
    /// <param name="encryptionConfiguration">The column key ring, written into the backup.</param>
    /// <param name="backupKeyring">The backup key ring, written into the backup.</param>
    /// <param name="metrics">Times each backup and is told of each one made.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Its logger.</param>
    public BackupRunner(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        IBackupSettingsService backupSettingsService, IBackupFolder backupFolder, IPostgresClient postgresClient,
        IDocumentFileStore documentFileStore, EncryptionConfiguration encryptionConfiguration,
        BackupKeyring backupKeyring, FinTrackMetrics metrics, TimeProvider timeProvider,
        ILogger<BackupRunner> logger)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _backupSettingsService = backupSettingsService;
        _backupFolder = backupFolder;
        _postgresClient = postgresClient;
        _documentFileStore = documentFileStore;
        _encryptionConfiguration = encryptionConfiguration;
        _backupKeyring = backupKeyring;
        _metrics = metrics;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<BackupFile> RunAsync(CancellationToken cancellationToken)
    {
        long startedAt = Stopwatch.GetTimestamp();
        BackupFile backup;

        try
        {
            backup = await MakeAsync(cancellationToken);
        }
        catch
        {
            _metrics.BackupRan(Stopwatch.GetElapsedTime(startedAt), succeeded: false);
            throw;
        }

        _metrics.BackupRan(Stopwatch.GetElapsedTime(startedAt), succeeded: true);

        return backup;
    }

    /// <summary>
    /// Makes the backup, see <see cref="RunAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">Stops the work, leaving no backup.</param>
    private async Task<BackupFile> MakeAsync(CancellationToken cancellationToken)
    {
        BackupSettings settings = await _backupSettingsService.GetAsync(cancellationToken)
                                  ?? throw new BackupFailedException(
                                      "No backup password is saved. Set one on the Backups page.");

        int unfinished = _backupFolder.RemoveUnfinished();

        if (unfinished > 0)
        {
            _logger.LogUnfinishedBackupsRemoved(unfinished);
        }

        PostgresClientVersion pgDump = await _postgresClient.GetVersionAsync(cancellationToken);
        string connectionString = await ConnectionStringAsync(cancellationToken);

        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(cancellationToken);

        string serverVersion = await ScalarAsync<string>(connection, null, "SHOW server_version", cancellationToken);

        int serverMajor = await ScalarAsync<int>(connection, null,
            "SELECT current_setting('server_version_num')::int / 10000", cancellationToken);

        if (pgDump.Major != serverMajor)
        {
            throw new BackupFailedException(
                $"pg_dump is version {pgDump.Text} but the database is Postgres {serverVersion}. They need the same " +
                "major version, so install the matching client tools.");
        }

        // Counted and dumped in one snapshot, which pg_dump joins and this transaction holds open until it's done
        await using NpgsqlTransaction transaction =
            await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        await using (NpgsqlCommand readOnly = new("SET TRANSACTION READ ONLY", connection, transaction))
        {
            await readOnly.ExecuteNonQueryAsync(cancellationToken);
        }

        string snapshot = await ScalarAsync<string>(connection, transaction, "SELECT pg_export_snapshot()",
            cancellationToken);

        DateTime madeAt = _timeProvider.UtcNow;
        ScheduledBackupManifest manifest = new()
        {
            Created = madeAt,
            AppVersion = AppVersion,
            PostgresVersion = serverVersion,
            PgDumpVersion = pgDump.Text,
            Documents = 0,
            Tables = await CountRowsAsync(connection, transaction, cancellationToken)
        };

        BackupPaths paths = _backupFolder.PathsFor(madeAt);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.Finished)!);

        try
        {
            await WriteZipAsync(paths.Unfinished, settings.Password, manifest, connectionString, snapshot,
                cancellationToken);

            File.Move(paths.Unfinished, paths.Finished);
        }
        catch
        {
            File.Delete(paths.Unfinished);
            throw;
        }

        await transaction.CommitAsync(cancellationToken);

        int removed = _backupFolder.RemoveOldest(settings.Keep);
        FileInfo made = new(paths.Finished);
        _logger.LogBackupMade(made.Name, made.Length, removed);
        _metrics.NewestBackupFound(new DateTimeOffset(DateTime.SpecifyKind(madeAt, DateTimeKind.Utc)), made.Length);

        return new BackupFile(made.Name, _timeProvider.ToLocal(madeAt), made.Length);
    }

    /// <summary>
    /// The zip. The manifest goes last, so it counts the documents actually written.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="manifest">What it holds, but for its documents.</param>
    /// <param name="connectionString">The database's connection string, for pg_dump.</param>
    /// <param name="snapshot">The snapshot pg_dump dumps.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task WriteZipAsync(string path, string password, ScheduledBackupManifest manifest,
        string connectionString,
        string snapshot, CancellationToken cancellationToken)
    {
        await using FileStream file = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            bufferSize: 81920, useAsync: true);

        await using ZipArchive archive = await ZipArchive.CreateAsync(file, ZipArchiveMode.Create, leaveOpen: false,
            entryNameEncoding: null, cancellationToken);

        BackupZip zip = new(archive, password);

        await using (Stream entry = await zip.OpenEntryAsync(ScheduledBackupEntries.Keys, cancellationToken))
        {
            await entry.WriteAsync(Encoding.UTF8.GetBytes(KeysFile()), cancellationToken);
        }

        int documents = await WriteDocumentsAsync(zip, cancellationToken);

        // pg_dump compresses its custom format itself
        await using (Stream entry =

            await zip.OpenEntryAsync(ScheduledBackupEntries.Dump, CompressionLevel.NoCompression,
                         cancellationToken))
        {
            await _postgresClient.DumpAsync(connectionString, snapshot, entry, cancellationToken);
        }

        await using (Stream entry = await zip.OpenEntryAsync(ScheduledBackupEntries.Manifest, cancellationToken))
        {
            await JsonSerializer.SerializeAsync(entry, manifest with { Documents = documents }, Json,
                cancellationToken);
        }
    }

    /// <summary>
    /// Every document's file as it's kept, encrypted, named as the store names it so it goes back as it was. One
    /// deleted while the backup runs is left out.
    /// </summary>
    /// <param name="zip">The zip.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were written.</returns>
    private async Task<int> WriteDocumentsAsync(BackupZip zip, CancellationToken cancellationToken)
    {
        int written = 0;

        foreach (Guid documentId in _documentFileStore.List())
        {
            byte[] stored;

            try
            {
                stored = await _documentFileStore.ReadAsync(documentId, cancellationToken);
            }
            catch (FileNotFoundException)
            {
                continue;
            }

            // Encrypted already, so they don't compress
            string name = $"{ScheduledBackupEntries.DocumentsFolder}{documentId:N}{DocumentFileStore.Extension}";

            await using Stream entry = await zip.OpenEntryAsync(name, CompressionLevel.NoCompression,
                cancellationToken);

            await entry.WriteAsync(stored, cancellationToken);
            written++;
        }

        return written;
    }

    /// <summary>
    /// The key rings as lines for the <c>.env</c> file, so the backup can be read after the server is lost. A string
    /// can't be wiped, so this lives only as long as the write.
    /// </summary>
    private string KeysFile()
    {
        EncryptionConfiguration backupKeys = _backupKeyring.Configuration;

        return string.Create(CultureInfo.InvariantCulture, $"""
            # The keys this backup's database needs, for FinTrack's .env file. Without them it can't be read.
            {ScheduledBackupEntries.ColumnKeys}={_encryptionConfiguration.Format()}
            {ScheduledBackupEntries.ColumnCurrentKeyId}={_encryptionConfiguration.CurrentKeyId}
            {ScheduledBackupEntries.BackupKeys}={backupKeys.Format()}
            {ScheduledBackupEntries.BackupCurrentKeyId}={backupKeys.CurrentKeyId}

            """);
    }

    /// <summary>
    /// The app's connection string, password included, as the context has it.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<string> ConnectionStringAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return context.Database.GetConnectionString()
               ?? throw new BackupFailedException("The database's connection string isn't configured.");
    }

    /// <summary>
    /// Every table's rows, by <c>schema.table</c>, counted in the transaction's snapshot.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The snapshot's transaction.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<IReadOnlyDictionary<string, long>> CountRowsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        List<(string Schema, string Table)> tables = [];

        await using (NpgsqlCommand list = new("""
                         SELECT schemaname, tablename FROM pg_tables
                         WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
                         ORDER BY schemaname, tablename
                         """, connection, transaction))
        await using (NpgsqlDataReader reader = await list.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                tables.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        SortedDictionary<string, long> counts = new(StringComparer.Ordinal);

        foreach ((string schema, string table) in tables)
        {
            // Names come from the catalogue, quoted so any name is read as a name
            string sql = $"SELECT count(*) FROM {QuoteIdentifier(schema)}.{QuoteIdentifier(table)}";
            counts[$"{schema}.{table}"] = await ScalarAsync<long>(connection, transaction, sql, cancellationToken);
        }

        return counts;
    }

    /// <summary>
    /// An identifier quoted for Postgres.
    /// </summary>
    /// <param name="name">The identifier.</param>
    private static string QuoteIdentifier(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    /// <summary>
    /// The first column of the first row a statement returns.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction it runs in, null for none.</param>
    /// <param name="sql">The statement.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<T> ScalarAsync<T>(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string sql, CancellationToken cancellationToken)
    {
        await using NpgsqlCommand command = new(sql, connection, transaction);
        object? value = await command.ExecuteScalarAsync(cancellationToken);

        return (T)Convert.ChangeType(value!, typeof(T), CultureInfo.InvariantCulture);
    }
}
