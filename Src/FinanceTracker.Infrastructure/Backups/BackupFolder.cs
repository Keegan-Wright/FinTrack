using System.Globalization;
using System.Text.RegularExpressions;
using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// <see cref="IBackupFolder"/> over <see cref="BackupStorageSettings.Folder"/>. Backups are named
/// <c>fintrack-backup-yyyyMMdd-HHmmss.zip</c> by when they were made in UTC, so name order is age order, and written as
/// <c>.unfinished</c> until complete.
/// </summary>
/// <remarks>
/// Not registered by attribute, as it's only there when backups are turned on.
/// </remarks>
public sealed partial class BackupFolder : IBackupFolder
{
    private const string Prefix = "fintrack-backup-";
    private const string Extension = ".zip";
    private const string UnfinishedExtension = ".unfinished";
    private const string TimeFormat = "yyyyMMdd-HHmmss";

    private readonly string _folder;
    private readonly TimeProvider _timeProvider;

    /// <param name="storageSettings">Where backups go.</param>
    /// <param name="timeProvider">The clock, for showing when each was made.</param>
    /// <exception cref="InvalidOperationException">Backups are off.</exception>
    public BackupFolder(BackupStorageSettings storageSettings, TimeProvider timeProvider)
    {
        _folder = storageSettings.Folder
                  ?? throw new InvalidOperationException("Scheduled backups are off, there's no backup folder.");

        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public IReadOnlyList<BackupFile> List()
    {
        if (!Directory.Exists(_folder))
        {
            return [];
        }

        List<BackupFile> backups = [];

        foreach (FileInfo file in new DirectoryInfo(_folder).EnumerateFiles($"{Prefix}*{Extension}"))
        {
            if (TryMadeAt(file.Name, out DateTime madeAt))
            {
                backups.Add(new BackupFile(file.Name, _timeProvider.ToLocal(madeAt), file.Length));
            }
        }

        return backups.OrderByDescending(static x => x.Name, StringComparer.Ordinal).ToList();
    }

    /// <inheritdoc/>
    public FolderBackup? Newest()
    {
        if (!Directory.Exists(_folder))
        {
            return null;
        }

        FolderBackup? newest = null;

        foreach (FileInfo file in new DirectoryInfo(_folder).EnumerateFiles($"{Prefix}*{Extension}"))
        {
            if (!TryMadeAt(file.Name, out DateTime madeAt))
            {
                continue;
            }

            if (newest is null || string.CompareOrdinal(file.Name, newest.Name) > 0)
            {
                newest = new FolderBackup(file.Name, file.FullName, madeAt);
            }
        }

        return newest;
    }

    /// <inheritdoc/>
    public BackupPaths PathsFor(DateTime madeAt)
    {
        string name = string.Create(CultureInfo.InvariantCulture, $"{Prefix}{madeAt.ToString(TimeFormat,
            CultureInfo.InvariantCulture)}{Extension}");

        string finished = Path.Combine(_folder, name);

        return new BackupPaths(finished + UnfinishedExtension, finished);
    }

    /// <inheritdoc/>
    public int RemoveUnfinished()
    {
        if (!Directory.Exists(_folder))
        {
            return 0;
        }

        int removed = 0;

        foreach (string file in Directory.EnumerateFiles(_folder, $"{Prefix}*{Extension}{UnfinishedExtension}"))
        {
            File.Delete(file);
            removed++;
        }

        return removed;
    }

    /// <inheritdoc/>
    public int RemoveOldest(int keep)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);

        int removed = 0;

        foreach (BackupFile backup in List().Skip(keep))
        {
            File.Delete(Path.Combine(_folder, backup.Name));
            removed++;
        }

        return removed;
    }

    /// <summary>
    /// When a backup was made, read from its name, when it's named as one.
    /// </summary>
    /// <param name="name">The file's name.</param>
    /// <param name="madeAt">When it was made, in UTC.</param>
    private static bool TryMadeAt(string name, out DateTime madeAt)
    {
        madeAt = default;
        Match match = BackupName().Match(name);

        return match.Success && DateTime.TryParseExact(match.Groups["time"].Value, TimeFormat,
            CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out madeAt);
    }

    /// <summary>
    /// A backup's name, <c>fintrack-backup-yyyyMMdd-HHmmss.zip</c>.
    /// </summary>
    [GeneratedRegex(@"^fintrack-backup-(?<time>\d{8}-\d{6})\.zip$")]
    private static partial Regex BackupName();
}
