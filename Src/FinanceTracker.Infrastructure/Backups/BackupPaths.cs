namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// Where a backup is written while it's made, and where it's moved once finished.
/// </summary>
/// <param name="Unfinished">The file it's written to.</param>
/// <param name="Finished">The file it's moved to when it's complete.</param>
public sealed record BackupPaths(string Unfinished, string Finished);
