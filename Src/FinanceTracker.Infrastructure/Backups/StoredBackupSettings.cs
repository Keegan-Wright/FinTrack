using System.Text;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// The scheduled backup's settings as saved, one row for the whole instance. Its zip password is encrypted under the
/// backup key ring, and the row carries its own integrity tag under that key ring rather than the column keys' row
/// tag.
/// </summary>
public sealed class StoredBackupSettings
{
    /// <summary>
    /// The one row's id.
    /// </summary>
    public const int OnlyId = 1;

    /// <summary>
    /// What the tag's content starts with, changed when what it covers does.
    /// </summary>
    private const string TagFormat = "FinTrack backup settings v1";

    /// <summary>
    /// Always <see cref="OnlyId"/>, so two servers saving at once can't both add a row.
    /// </summary>
    public int Id { get; init; } = OnlyId;

    /// <summary>
    /// The zip password, encrypted under the backup key ring.
    /// </summary>
    public required string Password { get; set; }

    /// <summary>
    /// The HMAC over <see cref="TagContent"/> under the backup key ring.
    /// </summary>
    public required string Tag { get; set; }

    /// <summary>
    /// When it was last saved, in UTC.
    /// </summary>
    public DateTime Updated { get; set; }

    /// <summary>
    /// What the integrity tag covers. The format, the row's id and the stored password, each length prefixed.
    /// </summary>
    public byte[] TagContent()
    {
        using MemoryStream content = new();
        using (BinaryWriter writer = new(content, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(TagFormat);
            writer.Write(Id);
            writer.Write(Password);
        }

        return content.ToArray();
    }
}
