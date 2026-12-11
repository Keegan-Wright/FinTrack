namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// A scheduled backup in the backup folder.
/// </summary>
/// <param name="Name">Its file name, e.g. <c>fintrack-backup-20261211-030000.zip</c>.</param>
/// <param name="Created">When it was made, in the server's local time.</param>
/// <param name="Size">Its size, in bytes.</param>
public sealed record BackupFile(string Name, DateTime Created, long Size);
