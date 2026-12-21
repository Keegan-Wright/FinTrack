using System.ComponentModel;

namespace FinanceTracker.Contracts.Documents;

/// <summary>
/// A photo or PDF kept with a transaction, e.g. its receipt or a warranty claim, without the file itself, which is
/// fetched on its own.
/// </summary>
public class Document
{
    /// <summary>
    /// How many documents one transaction can have.
    /// </summary>
    public const int MaxPerTransaction = 10;

    /// <summary>
    /// Its id.
    /// </summary>
    [Description("The document's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// The transaction it's for, null when it's for a renewal.
    /// </summary>
    [Description("The id of the transaction it's for, null when it's for a renewal")]
    public Guid? TransactionId { get; init; }

    /// <summary>
    /// The renewal it's for, e.g. an insurance policy's schedule, null when it's for a transaction.
    /// </summary>
    [Description("The id of the renewal it's for, null when it's for a transaction")]
    public Guid? RenewalId { get; init; }

    /// <summary>
    /// What it is, e.g. the receipt or a warranty claim.
    /// </summary>
    [Description("What the document is, a receipt, warranty, support or other")]
    public DocumentKind Kind { get; init; }

    /// <summary>
    /// What the file was called, ending in its kind's extension.
    /// </summary>
    [Description("What the file is called")]
    public required string FileName { get; init; }

    /// <summary>
    /// Its media type, e.g. <c>image/jpeg</c> or <c>application/pdf</c>, from the file's content.
    /// </summary>
    [Description("The file's media type, e.g. image/jpeg or application/pdf")]
    public required string ContentType { get; init; }

    /// <summary>
    /// How big the file is, in bytes.
    /// </summary>
    [Description("How big the file is, in bytes")]
    public long Size { get; init; }

    /// <summary>
    /// When it was added, in UTC.
    /// </summary>
    [Description("When it was added")]
    public DateTime AddedAt { get; init; }

    /// <summary>
    /// Who added it, null when it was the user.
    /// </summary>
    [Description("Who added it, null when it was the user")]
    public string? AddedBy { get; init; }

    /// <summary>
    /// The text read from a receipt, e.g. its shop, items and total, null when none has been read.
    /// </summary>
    [Description("The text read from a receipt, null when none has been read")]
    public string? Text { get; init; }

    /// <summary>
    /// Whether the user can delete it, as they can change the transaction.
    /// </summary>
    [Description("Whether the user can delete it")]
    public bool CanDelete { get; init; }
}
