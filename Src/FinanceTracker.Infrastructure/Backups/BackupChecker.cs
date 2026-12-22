using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupChecker"/> reading the newest backup in the backup folder. Each problem is said so an admin knows
/// what to put right, as it's what they're notified.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it needs the backup key ring, only configured when backups are turned on.
/// </remarks>
public sealed class BackupChecker : IBackupChecker
{
    /// <summary>
    /// How long past its schedule the newest backup may be, for a run that's slow or retried.
    /// </summary>
    private static readonly TimeSpan Grace = TimeSpan.FromHours(1);

    /// <summary>
    /// How far ahead of the clock a manifest's time may be, for a clock put back a little since.
    /// </summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IBackupSettingsService _backupSettingsService;
    private readonly IBackupFolder _backupFolder;
    private readonly IPostgresClient _postgresClient;
    private readonly EncryptionConfiguration _encryptionConfiguration;
    private readonly BackupKeyring _backupKeyring;
    private readonly ISchedulerFactory _schedulerFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BackupChecker> _logger;

    /// <param name="backupSettingsService">The saved password.</param>
    /// <param name="backupFolder">The backups made.</param>
    /// <param name="postgresClient">Runs pg_restore.</param>
    /// <param name="encryptionConfiguration">The server's column key ring, for the backup's to match.</param>
    /// <param name="backupKeyring">The server's backup key ring, for the backup's to match.</param>
    /// <param name="schedulerFactory">Gives Quartz's scheduler, for when backups should have run.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Its logger.</param>
    public BackupChecker(IBackupSettingsService backupSettingsService, IBackupFolder backupFolder,
        IPostgresClient postgresClient, EncryptionConfiguration encryptionConfiguration, BackupKeyring backupKeyring,
        ISchedulerFactory schedulerFactory, TimeProvider timeProvider, ILogger<BackupChecker> logger)
    {
        _backupSettingsService = backupSettingsService;
        _backupFolder = backupFolder;
        _postgresClient = postgresClient;
        _encryptionConfiguration = encryptionConfiguration;
        _backupKeyring = backupKeyring;
        _schedulerFactory = schedulerFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<BackupCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        BackupSettings? settings;

        try
        {
            settings = await _backupSettingsService.GetAsync(cancellationToken);
        }
        catch (BackupSettingsTamperedException)
        {
            return BackupCheckResult.Failed(null,
                "The saved backup settings were changed outside FinTrack, so backups can't run. Save the password " +
                "again on the Backups page.");
        }

        if (settings is null)
        {
            return BackupCheckResult.Failed(null,
                "No backup password is saved, so backups can't run. Set one on the Backups page.");
        }

        BackupJobTiming timing = await TimingAsync(cancellationToken);
        FolderBackup? newest = _backupFolder.Newest();

        if (newest is null)
        {
            if (!timing.HasRun)
            {
                return BackupCheckResult.NothingToCheck;
            }

            return BackupCheckResult.Failed(null,
                "No backups have been made, though the backup job has run. Its history on the Automation page says " +
                "why.");
        }

        string? late = Lateness(newest, timing);

        if (late is not null)
        {
            return BackupCheckResult.Failed(newest.Name, late);
        }

        string? problem;

        try
        {
            problem = await ReadAsync(newest, settings.Password, cancellationToken);
        }
        catch (InvalidDataException)
        {
            // What a wrong password, a changed file or a broken zip all throw
            problem = $"{newest.Name} couldn't be opened with the saved password, or it's damaged.";
        }
        catch (BackupFailedException ex)
        {
            problem = ex.Message;
        }
        catch (IOException ex)
        {
            problem = $"{newest.Name} couldn't be read. {ex.Message}";
        }

        if (problem is not null)
        {
            return BackupCheckResult.Failed(newest.Name, problem);
        }

        return BackupCheckResult.Passed(newest.Name);
    }

    /// <summary>
    /// When the backup job runs, from its trigger.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<BackupJobTiming> TimingAsync(CancellationToken cancellationToken)
    {
        IScheduler scheduler = await _schedulerFactory.GetScheduler(cancellationToken);
        TriggerKey key = JobSchedules.KeyFor(JobNames.Backup);
        ITrigger? trigger = await scheduler.GetTrigger(key, cancellationToken);

        if (trigger is null)
        {
            return new BackupJobTiming(HasRun: false, IsPaused: true, Interval: null);
        }

        bool hasRun = trigger.PreviousFireTimeUtc is not null;

        if (await scheduler.GetTriggerState(key, cancellationToken) == TriggerState.Paused)
        {
            return new BackupJobTiming(hasRun, IsPaused: true, Interval: null);
        }

        DateTimeOffset? next = trigger.NextFireTimeUtc;

        if (next is null)
        {
            return new BackupJobTiming(hasRun, IsPaused: false, Interval: null);
        }

        DateTimeOffset? afterNext = trigger.GetFireTimeAfter(next);

        if (afterNext is null)
        {
            return new BackupJobTiming(hasRun, IsPaused: false, Interval: null);
        }

        return new BackupJobTiming(hasRun, IsPaused: false, afterNext.Value - next.Value);
    }

    /// <summary>
    /// What's wrong when the newest backup is older than the schedule says it should be, null when it's on time or
    /// backups are paused.
    /// </summary>
    /// <param name="newest">The newest backup.</param>
    /// <param name="timing">When the job runs.</param>
    private string? Lateness(FolderBackup newest, BackupJobTiming timing)
    {
        if (timing.IsPaused || timing.Interval is not { } interval)
        {
            return null;
        }

        if (_timeProvider.UtcNow - newest.MadeAt <= interval + Grace)
        {
            return null;
        }

        string madeAt = _timeProvider.ToLocal(newest.MadeAt).ToString("d MMM yyyy HH:mm", CultureInfo.CurrentCulture);

        return $"The newest backup is from {madeAt}, older than the schedule allows. A backup run was missed, e.g. " +
               "the server was off, or failed.";
    }

    /// <summary>
    /// Reads the whole backup, null when everything in it is sound.
    /// </summary>
    /// <param name="backup">The backup.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What's wrong, null for nothing.</returns>
    private async Task<string?> ReadAsync(FolderBackup backup, string password, CancellationToken cancellationToken)
    {
        await using FileStream file = new(backup.Path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 81920, useAsync: true);

        await using ZipArchive zip = await ZipArchive.CreateAsync(file, ZipArchiveMode.Read, leaveOpen: false,
            entryNameEncoding: null, cancellationToken);

        string? missing = MissingEntry(zip, backup.Name);

        if (missing is not null)
        {
            return missing;
        }

        string? unreadable = await ReadEveryEntryAsync(zip, backup.Name, password, cancellationToken);

        if (unreadable is not null)
        {
            return unreadable;
        }

        ScheduledBackupManifest? manifest = await ReadManifestAsync(zip, password, cancellationToken);
        string? manifestProblem = ManifestProblem(manifest, zip, backup.Name);

        if (manifestProblem is not null)
        {
            return manifestProblem;
        }

        string? keysProblem = await KeysProblemAsync(zip, backup.Name, password, cancellationToken);

        if (keysProblem is not null)
        {
            return keysProblem;
        }

        int items;

        await using (Stream dump = await zip.GetEntry(ScheduledBackupEntries.Dump)!.OpenAsync(password,
                         cancellationToken))
        {
            items = await _postgresClient.ListAsync(dump, cancellationToken);
        }

        if (items == 0)
        {
            return $"pg_restore found nothing in the database dump in {backup.Name}.";
        }

        _logger.LogBackupChecked(backup.Name, items, manifest!.Documents);

        return null;
    }

    /// <summary>
    /// What's missing when a file every backup holds isn't there, null when they all are.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="name">Its name, for the message.</param>
    private static string? MissingEntry(ZipArchive zip, string name)
    {
        foreach (string entry in (string[])
                 [ScheduledBackupEntries.Manifest, ScheduledBackupEntries.Keys, ScheduledBackupEntries.Dump])
        {
            if (zip.GetEntry(entry) is null)
            {
                return $"{name} has no {entry}, so it couldn't be restored from.";
            }
        }

        return null;
    }

    /// <summary>
    /// Reads every file to its end, which verifies its encryption, so a changed or cut short file fails here.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="name">Its name, for the message.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What's wrong, null for nothing.</returns>
    private static async Task<string?> ReadEveryEntryAsync(ZipArchive zip, string name, string password,
        CancellationToken cancellationToken)
    {
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (entry.EncryptionMethod != ZipEncryptionMethod.Aes256)
            {
                return $"{entry.FullName} in {name} isn't encrypted with AES-256, " +
                       "so the backup isn't one FinTrack made.";
            }

            await using Stream stream = await entry.OpenAsync(password, cancellationToken);
            await stream.CopyToAsync(Stream.Null, cancellationToken);
        }

        return null;
    }

    /// <summary>
    /// The backup's manifest, null when it isn't one.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<ScheduledBackupManifest?> ReadManifestAsync(ZipArchive zip, string password,
        CancellationToken cancellationToken)
    {
        await using Stream stream = await zip.GetEntry(ScheduledBackupEntries.Manifest)!.OpenAsync(password,
            cancellationToken);

        try
        {
            return await JsonSerializer.DeserializeAsync<ScheduledBackupManifest>(stream, Json, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// What's wrong with the manifest, null when it's sound and matches what the backup holds.
    /// </summary>
    /// <param name="manifest">The manifest, null when it couldn't be read.</param>
    /// <param name="zip">The backup.</param>
    /// <param name="name">Its name, for the message.</param>
    private string? ManifestProblem(ScheduledBackupManifest? manifest, ZipArchive zip, string name)
    {
        if (manifest is null)
        {
            return $"The manifest in {name} couldn't be read.";
        }

        if (manifest.Format != ScheduledBackupManifest.CurrentFormat)
        {
            return $"{name} is in backup format {manifest.Format}, which this version of FinTrack doesn't know.";
        }

        if (manifest.Created > _timeProvider.UtcNow + ClockSkew)
        {
            return $"The manifest in {name} says it was made in the future, so it can't be trusted.";
        }

        if (manifest.Tables.Count == 0)
        {
            return $"The manifest in {name} lists no tables.";
        }

        int documents = zip.Entries.Count(static x =>
            x.FullName.StartsWith(ScheduledBackupEntries.DocumentsFolder, StringComparison.Ordinal));

        if (documents != manifest.Documents)
        {
            return $"{name} holds {documents} documents but its manifest says {manifest.Documents}.";
        }

        return null;
    }

    /// <summary>
    /// What's wrong with the backup's key rings, null when they're there and are the server's.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="name">Its name, for the message.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<string?> KeysProblemAsync(ZipArchive zip, string name, string password,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> settings = await ReadKeysFileAsync(zip, password, cancellationToken);

        EncryptionConfiguration? columnKeys = Keyring(settings, ScheduledBackupEntries.ColumnKeys,
            ScheduledBackupEntries.ColumnCurrentKeyId);

        if (columnKeys is null)
        {
            return $"The column encryption keys in {name} are missing or unreadable, so its data couldn't be read.";
        }

        EncryptionConfiguration? backupKeys = Keyring(settings, ScheduledBackupEntries.BackupKeys,
            ScheduledBackupEntries.BackupCurrentKeyId);

        if (backupKeys is null)
        {
            return $"The backup encryption keys in {name} are missing or unreadable.";
        }

        if (!IsServersKeyring(columnKeys, _encryptionConfiguration))
        {
            return $"The column encryption keys in {name} aren't this server's, so its data couldn't be read with " +
                   "them.";
        }

        if (!IsServersKeyring(backupKeys, _backupKeyring.Configuration))
        {
            return $"The backup encryption keys in {name} aren't this server's.";
        }

        return null;
    }

    /// <summary>
    /// The settings in the backup's <c>keys.env</c>, by name. A string can't be wiped, so they live only as long as
    /// the check.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="password">The zip password.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<string, string>> ReadKeysFileAsync(ZipArchive zip, string password,
        CancellationToken cancellationToken)
    {
        await using Stream stream = await zip.GetEntry(ScheduledBackupEntries.Keys)!.OpenAsync(password,
            cancellationToken);

        using StreamReader reader = new(stream, Encoding.UTF8);

        Dictionary<string, string> settings = new(StringComparer.Ordinal);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.StartsWith('#'))
            {
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);

            if (equals > 0)
            {
                settings[line[..equals]] = line[(equals + 1)..];
            }
        }

        return settings;
    }

    /// <summary>
    /// A key ring from the backup's settings, null when it's missing, unreadable or lacks its current key.
    /// </summary>
    /// <param name="settings">The backup's settings.</param>
    /// <param name="keysName">The keys' setting.</param>
    /// <param name="currentKeyIdName">The current key's setting.</param>
    private static EncryptionConfiguration? Keyring(Dictionary<string, string> settings, string keysName,
        string currentKeyIdName)
    {
        if (!settings.TryGetValue(keysName, out string? keys) || string.IsNullOrWhiteSpace(keys) ||

            !settings.TryGetValue(currentKeyIdName, out string? currentKeyId) ||
            !int.TryParse(currentKeyId, NumberStyles.None, CultureInfo.InvariantCulture, out int current))
        {
            return null;
        }

        EncryptionConfiguration keyring;

        try
        {
            keyring = EncryptionConfiguration.Parse(keys, current);
        }
        catch (FormatException)
        {
            return null;
        }

        if (!keyring.Keys.ContainsKey(current))
        {
            return null;
        }

        return keyring;
    }

    /// <summary>
    /// Whether the backup's key ring is the server's. The server has the key the backup was made under, and every
    /// key both have is the same. The server may have keys added since, or ones retired.
    /// </summary>
    /// <param name="fromBackup">The backup's key ring.</param>
    /// <param name="servers">The server's.</param>
    private static bool IsServersKeyring(EncryptionConfiguration fromBackup, EncryptionConfiguration servers)
    {
        if (!servers.Keys.ContainsKey(fromBackup.CurrentKeyId))
        {
            return false;
        }

        foreach ((int id, byte[] key) in fromBackup.Keys)
        {
            if (servers.Keys.TryGetValue(id, out byte[]? serverKey) &&
                !CryptographicOperations.FixedTimeEquals(key, serverKey))
            {
                return false;
            }
        }

        return true;
    }
}
