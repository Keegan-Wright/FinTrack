namespace FinanceTracker.Infrastructure.Common.Documents;

/// <summary>
/// Gives modules the receipts the signed in user added whose text hasn't been read, and keeps the text once it is.
/// Only receipts on transactions the user still sees are given.
/// </summary>
public interface IReceiptTextStore
{
    /// <summary>
    /// The user's receipts whose text is still to be read, oldest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<UnreadReceipt>> GetUnreadReceiptsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// An unread receipt's file, decrypted.
    /// </summary>
    /// <param name="documentId">The receipt.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Its content, null when it's gone, been read or isn't a receipt any more.</returns>
    Task<byte[]?> ReadFileAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps the text read from an unread receipt. Nothing happens when it's gone, been read or isn't a receipt any
    /// more.
    /// </summary>
    /// <param name="documentId">The receipt.</param>
    /// <param name="text">What was read, null or blank when there was none, so it isn't read again.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task SaveTextAsync(Guid documentId, string? text, CancellationToken cancellationToken);
}
