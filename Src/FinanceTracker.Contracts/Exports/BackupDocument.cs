using System.ComponentModel;
using FinanceTracker.Contracts.Documents;

namespace FinanceTracker.Contracts.Exports;

/// <summary>
/// A document in a backup's <c>documents.json</c>, with where its file is in the zip, under its own name.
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
    /// The transaction it's kept with, as in <c>transactions.json</c>, null when it's kept with a renewal.
    /// </summary>
    [Description("The id of the transaction it's kept with, null when it's kept with a renewal")]
    public Guid? TransactionId { get; init; }

    /// <summary>
    /// The renewal it's kept with, as in <c>renewals.json</c>, null when it's kept with a transaction.
    /// </summary>
    [Description("The id of the renewal it's kept with, null when it's kept with a transaction")]
    public Guid? RenewalId { get; init; }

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
    /// The text read from a receipt, null when none has been read.
    /// </summary>
    [Description("The text read from a receipt, null when none has been read")]
    public string? Text { get; init; }

    /// <summary>
    /// Where its file is in the zip, e.g. <c>documents/till.jpg</c>, or <c>documents/till (2).jpg</c> when another
    /// has the same name.
    /// </summary>
    [Description("Where the file is in the zip")]
    public required string File { get; init; }
}
