namespace FinanceTracker.Contracts.Backups;

/// <summary>
/// How many scheduled backups can be kept.
/// </summary>
public static class BackupKeepRules
{
    /// <summary>
    /// How many are kept until an admin changes it, a week of daily backups.
    /// </summary>
    public const int Default = 7;

    /// <summary>
    /// The fewest that can be kept.
    /// </summary>
    public const int Minimum = 1;

    /// <summary>
    /// The most that can be kept, two months of daily backups.
    /// </summary>
    public const int Maximum = 60;
}
