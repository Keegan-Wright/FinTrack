using FinanceTracker.Contracts.Imports;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Brings transactions in from a file, e.g. history from before the bank connection's or another app's export, into
/// one of the user's own accounts or cards. CSV, OFX and QIF files up to <see cref="FileUploads.MaxSize"/>.
/// </summary>
public interface IImportsService
{
    /// <summary>
    /// The user's own accounts and cards that transactions can be imported into, by bank then name. The user's own
    /// copy of a joint account whose other copy is shown is left out, as what's imported into it would never show.
    /// </summary>
    Task<List<ImportAccount>> GetImportAccountsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads a file for one of the user's own accounts or cards, without saving anything. Its format is worked out
    /// from its content. How a CSV or QIF file reads is guessed from it when <paramref name="options"/> is null.
    /// </summary>
    /// <param name="accountId">The account or card it's for.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="options">How a CSV or QIF file reads, null to guess.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What it reads as.</returns>
    /// <exception cref="NotFoundException">The user can't import into an account or card with
    /// <paramref name="accountId"/>, see <see cref="GetImportAccountsAsync"/>.</exception>
    /// <exception cref="InvalidOperationException">The file is empty, too big, or not one that can be imported.
    /// </exception>
    Task<ImportPreview> PreviewImportAsync(Guid accountId, string fileName, Stream content, ImportOptions? options,
        CancellationToken cancellationToken);
}
