using FinanceTracker.Contracts.Documents;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Photos and PDFs kept with the transactions the user sees, e.g. receipts, warranty claims and support chats.
/// Anyone who sees a transaction sees its documents, and whoever can change it can add, change or delete them.
/// </summary>
public interface IDocumentsService
{
    /// <summary>
    /// The documents on a transaction the user sees, oldest first.
    /// </summary>
    /// <exception cref="NotFoundException">The user sees no transaction with <paramref name="transactionId"/>.
    /// </exception>
    Task<List<Document>> GetDocumentsAsync(Guid transactionId, CancellationToken cancellationToken);

    /// <summary>
    /// Every transaction in the user's view with documents, or with a day to return what was bought by or its
    /// warranty's end, newest first, each with its documents. Shared accounts' are left out when the user chose just
    /// their own.
    /// </summary>
    Task<List<DocumentedTransaction>> GetDocumentedTransactionsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a document to a transaction the user can change. The file is checked from its content. It can be a JPEG,
    /// PNG, WebP or HEIC photo, or a PDF, up to <see cref="FileUploads.MaxSize"/>, and at most
    /// <see cref="Document.MaxPerTransaction"/> on one transaction. It's kept as it is, encrypted.
    /// </summary>
    /// <param name="transactionId">The transaction.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The document added.</returns>
    /// <exception cref="NotFoundException">The user can't change a transaction with
    /// <paramref name="transactionId"/>.</exception>
    /// <exception cref="InvalidOperationException">The file isn't one a document can be, is too big, the transaction
    /// has as many as it can, or it's pending.</exception>
    Task<Document> AddDocumentAsync(Guid transactionId, DocumentKind kind, string fileName, Stream content,
        CancellationToken cancellationToken);

    /// <summary>
    /// The documents kept with renewal <paramref name="renewalId"/>, oldest first.
    /// </summary>
    /// <param name="renewalId">The renewal, one the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user sees no such renewal.</exception>
    Task<List<Document>> GetRenewalDocumentsAsync(Guid renewalId, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps a document with renewal <paramref name="renewalId"/>, e.g. its policy schedule, the file encrypted.
    /// </summary>
    /// <param name="renewalId">The renewal, one the user can change.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The document added.</returns>
    /// <exception cref="NotFoundException">The user can't change such a renewal.</exception>
    /// <exception cref="InvalidOperationException">The file isn't one a document can be, is too big, or the renewal
    /// has as many as it can.</exception>
    Task<Document> AddRenewalDocumentAsync(Guid renewalId, DocumentKind kind, string fileName, Stream content,
        CancellationToken cancellationToken);

    /// <summary>
    /// Says what a document on a transaction the user can change is.
    /// </summary>
    /// <returns>The document as it is now.</returns>
    /// <exception cref="NotFoundException">The user can't change a transaction with that document.</exception>
    /// <exception cref="InvalidOperationException">The kind isn't one there is.</exception>
    Task<Document> ChangeDocumentKindAsync(Guid documentId, ChangeDocumentKind request,
        CancellationToken cancellationToken);

    /// <summary>
    /// A document on a transaction the user sees.
    /// </summary>
    /// <exception cref="NotFoundException">The user sees no document with <paramref name="documentId"/>.</exception>
    Task<Document> GetDocumentAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a document's file to <paramref name="destination"/>, decrypted, as it was added.
    /// </summary>
    /// <exception cref="NotFoundException">The user sees no document with <paramref name="documentId"/>.</exception>
    Task WriteDocumentFileAsync(Guid documentId, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a document, and its file, from a transaction the user can change.
    /// </summary>
    /// <exception cref="NotFoundException">The user can't change a transaction with that document.</exception>
    Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken);
}
