namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// The scheduled backup's settings, read back for a run.
/// </summary>
/// <param name="Password">The zip password, decrypted. A string can't be wiped, so hold it no longer than the run.
/// </param>
/// <param name="Keep">How many backups are kept.</param>
public sealed record BackupSettings(string Password, int Keep);
