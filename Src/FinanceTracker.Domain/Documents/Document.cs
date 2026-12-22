using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Renewals;

namespace FinanceTracker.Domain.Documents;

/// <summary>
/// A photo or PDF kept with a transaction, e.g. its receipt, a warranty claim or a support chat, see
/// <see cref="DocumentKind"/>. The file itself is kept encrypted outside the database, under the document's id. Whoever
/// can see the transaction sees its documents.
/// </summary>
public sealed class Document : AggregateRoot
{
    /// <summary>
    /// The longest a <see cref="FileName"/> is kept, longer ones lose the end of their name but keep the extension.
    /// </summary>
    public const int MaxFileNameLength = 200;

    /// <summary>
    /// The most of the text read from a receipt that's kept, the rest is cut off.
    /// </summary>
    public const int MaxTextLength = 8000;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private Document()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">Who added it.</param>
    /// <param name="transactionId">The transaction it's for, null when it's for a renewal.</param>
    /// <param name="renewalId">The renewal it's for, null when it's for a transaction.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file was called.</param>
    /// <param name="fileType">What kind of file it is.</param>
    /// <param name="size">How big the file is, in bytes.</param>
    private Document(Guid userId, Guid? transactionId, Guid? renewalId, DocumentKind kind, string fileName,
        DocumentFileType fileType, long size)
        : base(userId)
    {
        TransactionId = transactionId;
        RenewalId = renewalId;
        Kind = kind;
        FileName = fileName;
        FileType = fileType;
        Size = size;
    }

    /// <summary>
    /// The transaction it's for, null when it's for a renewal.
    /// </summary>
    public Guid? TransactionId { get; private set; }

    /// <summary>
    /// The renewal it's for, e.g. an insurance policy's schedule, null when it's for a transaction.
    /// </summary>
    public Guid? RenewalId { get; private set; }

    /// <summary>
    /// What it is, e.g. the receipt or a warranty claim.
    /// </summary>
    public DocumentKind Kind { get; private set; }

    /// <summary>
    /// What the file was called when it was added, given back when it's downloaded.
    /// </summary>
    public string FileName { get; private set; }

    /// <summary>
    /// What kind of file it is, from its content.
    /// </summary>
    public DocumentFileType FileType { get; private set; }

    /// <summary>
    /// How big the file is, in bytes.
    /// </summary>
    public long Size { get; private set; }

    /// <summary>
    /// The text read from it, e.g. a receipt's shop, items and total, null when it hasn't been read or had none.
    /// </summary>
    public string? Text { get; private set; }

    /// <summary>
    /// When its text was read, in UTC, null when it hasn't been. Set even when there was no text, so it isn't read
    /// again.
    /// </summary>
    public DateTime? TextReadAt { get; private set; }

    /// <summary>
    /// Whether its text is still to be read. Only receipts are read.
    /// </summary>
    public bool IsUnreadReceipt => Kind == DocumentKind.Receipt && TextReadAt is null;

    /// <summary>
    /// A document for <paramref name="transaction"/>, once its content is checked to be one a document can be.
    /// </summary>
    /// <param name="userId">Who's adding it.</param>
    /// <param name="transaction">The transaction it's for.</param>
    /// <param name="documentsAlready">How many documents the transaction has already.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file is called, null or blank for none.</param>
    /// <param name="content">The file's content.</param>
    /// <exception cref="DomainRuleException">The transaction is pending or has
    /// <see cref="DocumentFiles.MaxPerTransaction"/> documents, the kind isn't one there is, or the file is empty, too
    /// big or not a kind a document can be.</exception>
    public static Document Attach(Guid userId, BankTransaction transaction, int documentsAlready, DocumentKind kind,
        string? fileName, ReadOnlySpan<byte> content)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        EnsureKnown(kind);

        // A pending transaction can be replaced by its settled one under another id, which would lose the document
        if (transaction.IsPending)
        {
            throw new DomainRuleException("Documents can be added once the bank has settled the payment.");
        }

        if (documentsAlready >= DocumentFiles.MaxPerTransaction)
        {
            throw new DomainRuleException(
                $"A transaction can have {DocumentFiles.MaxPerTransaction} documents. Delete one to add another.");
        }

        DocumentFileType fileType = CheckedFileType(content);

        return new Document(userId, transaction.Id, null, kind, NameFor(fileName, fileType), fileType,
            content.Length);
    }

    /// <summary>
    /// A document for <paramref name="renewal"/>, e.g. its policy schedule, once its content is checked to be one a
    /// document can be.
    /// </summary>
    /// <param name="userId">Who's adding it.</param>
    /// <param name="renewal">The renewal it's for.</param>
    /// <param name="documentsAlready">How many documents the renewal has already.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file is called, null or blank for none.</param>
    /// <param name="content">The file's content.</param>
    /// <exception cref="DomainRuleException">The renewal has <see cref="DocumentFiles.MaxPerTransaction"/> documents,
    /// the kind isn't one there is, or the file is empty, too big or not a kind a document can be.</exception>
    public static Document Attach(Guid userId, Renewal renewal, int documentsAlready, DocumentKind kind,
        string? fileName, ReadOnlySpan<byte> content)
    {
        ArgumentNullException.ThrowIfNull(renewal);
        EnsureKnown(kind);

        if (documentsAlready >= DocumentFiles.MaxPerTransaction)
        {
            throw new DomainRuleException(
                $"A renewal can have {DocumentFiles.MaxPerTransaction} documents. Delete one to add another.");
        }

        DocumentFileType fileType = CheckedFileType(content);

        return new Document(userId, null, renewal.Id, kind, NameFor(fileName, fileType), fileType, content.Length);
    }

    /// <summary>
    /// What kind of file <paramref name="content"/> is, once it's checked to be one a document can be.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <exception cref="DomainRuleException">The file is empty, too big or not a kind a document can be.</exception>
    private static DocumentFileType CheckedFileType(ReadOnlySpan<byte> content)
    {
        if (content.IsEmpty)
        {
            throw new DomainRuleException("The file is empty.");
        }

        if (content.Length > DocumentFiles.MaxSize)
        {
            throw new DomainRuleException("A file can be up to 10 MB.");
        }

        if (DocumentFiles.Detect(content) is not { } fileType)
        {
            throw new DomainRuleException("A document can be a photo (JPEG, PNG, WebP or HEIC) or a PDF.");
        }

        return fileType;
    }

    /// <summary>
    /// Says what it is, e.g. that it's a warranty claim rather than the receipt.
    /// </summary>
    /// <param name="kind">What it is.</param>
    /// <returns>Whether that changed it.</returns>
    /// <exception cref="DomainRuleException">The kind isn't one there is.</exception>
    public bool ChangeKind(DocumentKind kind)
    {
        EnsureKnown(kind);

        if (Kind == kind)
        {
            return false;
        }

        Kind = kind;

        return true;
    }

    /// <summary>
    /// Keeps the text read from it, trimmed and cut to <see cref="MaxTextLength"/>.
    /// </summary>
    /// <param name="text">What was read, null or blank when there was none.</param>
    /// <param name="readAt">When it was read, in UTC.</param>
    public void ReadText(string? text, DateTime readAt)
    {
        string trimmed = text?.Trim() ?? "";

        if (trimmed.Length > MaxTextLength)
        {
            trimmed = trimmed[..MaxTextLength].TrimEnd();
        }

        Text = trimmed.Length == 0 ? null : trimmed;
        TextReadAt = readAt;
    }

    /// <summary>
    /// Moves it onto <paramref name="transactionId"/>, the same transaction as another copy of a joint account has
    /// it, so it shows where the transaction is shown.
    /// </summary>
    /// <param name="transactionId">The other copy's transaction.</param>
    public void MoveTo(Guid transactionId) => TransactionId = transactionId;

    /// <summary>
    /// Refuses a kind that isn't one of <see cref="DocumentKind"/>'s, as an API caller can send any number.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <exception cref="DomainRuleException">It isn't one there is.</exception>
    private static void EnsureKnown(DocumentKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new DomainRuleException("A document is a receipt, warranty, support or other.");
        }
    }

    /// <summary>
    /// The name the file is kept under. What it was called without any folders, cut to
    /// <see cref="MaxFileNameLength"/>, ending in its kind's extension, or <c>document</c> when it had none.
    /// </summary>
    /// <param name="fileName">What the file was called.</param>
    /// <param name="fileType">What kind of file it is.</param>
    private static string NameFor(string? fileName, DocumentFileType fileType)
    {
        string extension = DocumentFiles.Extension(fileType);
        string name = Path.GetFileNameWithoutExtension(Path.GetFileName(fileName?.Replace('\\', '/') ?? "")).Trim();

        if (name.Length == 0)
        {
            name = "document";
        }

        int room = MaxFileNameLength - extension.Length;

        if (name.Length > room)
        {
            name = name[..room];
        }

        return name + extension;
    }
}
