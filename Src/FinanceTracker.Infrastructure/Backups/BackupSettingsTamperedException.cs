using System.Security.Cryptography;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// The saved backup settings' integrity tag doesn't match them, so they were changed outside the app or under a key
/// no longer in the backup key ring.
/// </summary>
public sealed class BackupSettingsTamperedException : CryptographicException
{
    /// <summary>
    /// The exception with its standard message.
    /// </summary>
    public BackupSettingsTamperedException()
        : base("The saved backup settings don't match their integrity tag. Save the backup password again.")
    {
    }
}
