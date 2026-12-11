namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// A backup in the backup folder, as the server sees it.
/// </summary>
/// <param name="Name">Its file name.</param>
/// <param name="Path">Its full path.</param>
/// <param name="MadeAt">When it was made, in UTC, read from its name.</param>
public sealed record FolderBackup(string Name, string Path, DateTime MadeAt);
