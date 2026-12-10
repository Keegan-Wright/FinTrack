using System.ComponentModel;
using FinanceTracker.Contracts.Documents;

namespace FinanceTracker.Contracts.Exports;

/// <summary>
/// A document in a backup's <c>documents.json</c>, with where its file is in the zip. The file is under its id rather
/// than its name, as names in a zip can be read even with a password.
/// </summary>
public class BackupDocument
{
    /// <summary>
    /// The folder the files are in.
    /// </summary>
    public const string Folder = "documents";

    /// <summary>
    /// Its id.
    /// </summary>
    [Description("The document's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// The transaction it's kept with, as in <c>transactions.json</c>.
    /// </summary>
    [Description("The id of the transaction it's kept with")]
    public Guid TransactionId { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    [Description("What the document is, a receipt, warranty, support or other")]
    public DocumentKind Kind { get; init; }

    /// <summary>
    /// What the file was called when it was added.
    /// </summary>
    [Description("What the file was called when it was added")]
    public required string FileName { get; init; }

    /// <summary>
    /// The file's media type.
    /// </summary>
    [Description("The file's media type")]
    public required string ContentType { get; init; }

    /// <summary>
    /// When it was added, in UTC.
    /// </summary>
    [Description("When it was added, in UTC")]
    public DateTime AddedAt { get; init; }

    /// <summary>
    /// Who added it, null when it was the user.
    /// </summary>
    [Description("Who added it, null when it was the user")]
    public string? AddedBy { get; init; }

    /// <summary>
    /// Where its file is in the zip, e.g. <c>documents/0f8fad5bd9cb469fa16570867728950e.jpg</c>.
    /// </summary>
    [Description("Where the file is in the zip")]
    public required string File { get; init; }

    /// <summary>
    /// Where <paramref name="document"/>'s file goes in the zip, under its id with its name's extension.
    /// </summary>
    /// <param name="document">The document.</param>
    public static string PathFor(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return $"{Folder}/{document.Id:N}{Path.GetExtension(document.FileName)}";
    }
}
