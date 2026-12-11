namespace FinanceTracker.Infrastructure.Documents;

/// <summary>
/// Keeps documents' files, already encrypted, outside the database, each under its document's id.
/// </summary>
public interface IDocumentFileStore
{
    /// <summary>
    /// Keeps a document's file, replacing any it had. Written whole or not at all.
    /// </summary>
    /// <param name="documentId">The document.</param>
    /// <param name="stored">The file as it's kept.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteAsync(Guid documentId, byte[] stored, CancellationToken cancellationToken);

    /// <summary>
    /// A document's file as it's kept.
    /// </summary>
    /// <param name="documentId">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="FileNotFoundException">There's no file for it.</exception>
    Task<byte[]> ReadAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>
    /// The documents there's a file for.
    /// </summary>
    IReadOnlyList<Guid> List();

    /// <summary>
    /// Deletes a document's file. Nothing happens when there's none.
    /// </summary>
    /// <param name="documentId">The document.</param>
    void Delete(Guid documentId);
}
