namespace FinanceTracker.Ai.Receipts;

/// <summary>
/// Reads the text of the signed in user's receipts, so they can be searched. PDFs have theirs taken out, photos are
/// read by the user's own model when it can see images. Only for users with AI turned on, while the install has the
/// chat on.
/// </summary>
public interface IReceiptReader
{
    /// <summary>
    /// Reads every receipt of theirs still to be read, one at a time.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were read.</returns>
    /// <exception cref="Chat.AiBusyException">The user has an answer on its way, try again later.</exception>
    /// <exception cref="Providers.AiProviderUnavailableException">The AI server couldn't be reached, try again later.
    /// </exception>
    Task<int> ReadUnreadAsync(CancellationToken cancellationToken);
}
