namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// A scheduled backup couldn't be made, with why in words an admin can act on, e.g. the Postgres client is missing or
/// doesn't match the server.
/// </summary>
public sealed class BackupFailedException : Exception
{
    /// <param name="message">Why.</param>
    public BackupFailedException(string message) : base(message)
    {
    }

    /// <param name="message">Why.</param>
    /// <param name="innerException">What went wrong underneath.</param>
    public BackupFailedException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
