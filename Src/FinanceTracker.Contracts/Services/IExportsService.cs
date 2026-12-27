using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's data as files to keep, open in a spreadsheet or take elsewhere. Only ever their own.
/// </summary>
public interface IExportsService
{
    /// <summary>
    /// Writes the user's transactions matching <paramref name="filter"/> to <paramref name="destination"/> as CSV, the
    /// same ones the transactions page lists for it, newest first. UTF-8 with a byte order mark, so spreadsheets read
    /// <c>£</c> and accents, the day where the user is as the app's culture writes a date, and amounts with a dot and
    /// no currency symbol, so they read as numbers.
    /// </summary>
    Task WriteTransactionsCsvAsync(FilterTransactions filter, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a backup of everything the user has to <paramref name="destination"/> as a zip. A JSON file for each
    /// kind of data, in the shapes the API returns, a <c>transactions.csv</c> as
    /// <see cref="WriteTransactionsCsvAsync"/> writes it, and a <c>manifest.json</c> saying when it was made, which
    /// format it's in and how many of each there are. Encrypted with AES-256 when <paramref name="backup"/> has a
    /// password, which every file in it then needs to open. The files' names aren't encrypted, as zips don't hide them.
    /// </summary>
    Task WriteBackupAsync(ExportBackup backup, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// What moving to another app would take with it, and what that app has no place for.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AppExportSummary> GetAppExportSummaryAsync(OtherApp app, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the user's own accounts, settled transactions, budgets and rules to <paramref name="destination"/> as a
    /// zip in another app's own format, as far as it takes them. Not encrypted, as the app has to read it.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="destination">Where the zip goes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteAppExportAsync(OtherApp app, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// The pay periods there's a statement for, newest first. Today's back to the one the user's oldest transaction
    /// is in. Just today's when they have no transactions yet.
    /// </summary>
    Task<List<PayPeriod>> GetStatementPeriodsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes a PDF statement of the pay period named after <paramref name="month"/> to
    /// <paramref name="destination"/>. Money in and out across all accounts, spending by tag, bills, budgets, savings
    /// goals and debts as they stand now, and every transaction in the period. A calendar month when the user's pay
    /// isn't picked up.
    /// </summary>
    Task WriteStatementAsync(int year, int month, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the monthly review of the period named after <paramref name="month"/> to <paramref name="destination"/>
    /// as a PDF, see <see cref="IReviewService.GetMonthAsync"/>.
    /// </summary>
    Task WriteReviewAsync(int year, int month, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the year in review to <paramref name="destination"/> as a PDF, see
    /// <see cref="IReviewService.GetYearAsync"/>.
    /// </summary>
    Task WriteYearReviewAsync(int year, bool taxYear, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the net worth from <paramref name="from"/> to <paramref name="destination"/> as a PDF, see
    /// <see cref="INetWorthService.GetNetWorthAsync"/>.
    /// </summary>
    /// <param name="from">The first day, null for all of it.</param>
    /// <param name="destination">Where the PDF goes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteNetWorthAsync(DateOnly? from, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the net worth projection, with <paramref name="whatIf"/> tried on it, to
    /// <paramref name="destination"/> as a PDF, see <see cref="INetWorthService.GetProjectionAsync"/>.
    /// </summary>
    /// <param name="whatIf">The change tried without saving it, <see cref="ProjectionWhatIf.None"/> for none.</param>
    /// <param name="destination">Where the PDF goes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteProjectionAsync(ProjectionWhatIf whatIf, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a PDF of the report <paramref name="report"/> asks for to <paramref name="destination"/>. The
    /// breakdown the reports page shows for its filters, with each year's months as a chart and a table.
    /// </summary>
    Task WriteReportAsync(ExportReport report, Stream destination, CancellationToken cancellationToken);

    /// <summary>
    /// What the user has added to their "if something happens to me" pack, empty until they add something.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmergencyPack> GetEmergencyPackAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves the people to contact and the free text section of the user's pack, replacing what was there.
    /// </summary>
    /// <param name="pack">What to keep.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmergencyPack> SaveEmergencyPackAsync(SaveEmergencyPack pack, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the user's pack to <paramref name="destination"/>, a PDF in a zip encrypted with AES-256 when
    /// <paramref name="pack"/> has a password, and notes the day it was made so the reminder waits 6 months.
    /// </summary>
    /// <param name="pack">The password, if any.</param>
    /// <param name="destination">Where the zip goes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteEmergencyPackAsync(ExportEmergencyPack pack, Stream destination, CancellationToken cancellationToken);
}
