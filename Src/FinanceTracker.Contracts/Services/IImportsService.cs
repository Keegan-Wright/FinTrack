using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;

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

    /// <summary>
    /// Imports a file's transactions into one of the user's own accounts or cards, read as
    /// <see cref="PreviewImportAsync"/> reads it. Those already here are left out, and those possibly here unless
    /// <paramref name="includePossible"/>. Rules, transfer matching, bills and pay then run over what came in, and the
    /// account's balance history is worked out again.
    /// </summary>
    /// <param name="accountId">The account or card it's for.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="options">How a CSV or QIF file reads, null to read it as the preview would.</param>
    /// <param name="includePossible">Whether to import those possibly here too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What it did.</returns>
    /// <exception cref="NotFoundException">The user can't import into an account or card with
    /// <paramref name="accountId"/>.</exception>
    /// <exception cref="InvalidOperationException">The file can't be imported, or has nothing new in it.</exception>
    Task<ImportResult> ImportAsync(Guid accountId, string fileName, Stream content, ImportOptions? options,
        bool includePossible, CancellationToken cancellationToken);

    /// <summary>
    /// Reads another app's own export, an <see cref="OtherApp"/>'s zip or CSV, and works out what bringing it over
    /// would do, without saving anything. Its accounts are matched to the user's by name when
    /// <paramref name="options"/> doesn't say. Its categories become tags.
    /// </summary>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="options">What the user chose, null for the suggestions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What it holds and what would come over.</returns>
    /// <exception cref="NotFoundException">The user can't import into one of the accounts chosen.</exception>
    /// <exception cref="InvalidOperationException">The file is empty, too big, or not an export FinTrack knows.
    /// </exception>
    Task<AppImportPreview> PreviewAppImportAsync(string fileName, Stream content, AppImportOptions? options,
        CancellationToken cancellationToken);

    /// <summary>
    /// Brings another app's export over, as <see cref="PreviewAppImportAsync"/> says it would. Transactions already
    /// here take its tags, splits and notes unless the user has set their own, and the rest come in as one import an
    /// account, each undone on its own. Bringing the same export again adds nothing twice.
    /// </summary>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="options">What the user chose.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What it did.</returns>
    /// <exception cref="NotFoundException">The user can't import into one of the accounts chosen.</exception>
    /// <exception cref="InvalidOperationException">The file can't be read, or there's nothing new in it.</exception>
    Task<AppImportResult> ImportFromAppAsync(string fileName, Stream content, AppImportOptions options,
        CancellationToken cancellationToken);

    /// <summary>
    /// The user's imports into their own accounts and cards, newest first.
    /// </summary>
    Task<List<PastImport>> GetImportsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Undoes one of the user's imports, deleting the transactions it brought in, with anything added to them since,
    /// and working out what they touched again.
    /// </summary>
    /// <param name="importId">The import.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user has no import with <paramref name="importId"/>.</exception>
    Task UndoImportAsync(Guid importId, CancellationToken cancellationToken);

#if DEBUG
    /// <summary>
    /// The Debug page's test history. Copies the user's own accounts' history back, step by step, to
    /// <see cref="TestHistory.Years"/> before today, before each account's first transaction, with spending a little
    /// cheaper the further back. One import per account named <see cref="TestHistory.FileName"/>, undone to remove it.
    /// Accounts anyone else sees are left alone. Debug builds only.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task CopyHistoryBackAsync(CancellationToken cancellationToken);
#endif
}
