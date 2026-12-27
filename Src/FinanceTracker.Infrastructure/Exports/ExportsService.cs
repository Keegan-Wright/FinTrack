using System.IO.Compression;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Infrastructure.Exports.Reports;
using FinanceTracker.Infrastructure.Exports.Statements;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.OtherApps;
using FinanceTracker.Infrastructure.Reviews;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;

namespace FinanceTracker.Infrastructure.Exports;

/// <summary>
/// Exports through the same services the pages read, so an export is exactly what the user sees and only theirs.
/// Rows are written as they're read.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IExportsService>]
public sealed class ExportsService : IExportsService
{
    private readonly ITransactionsService _transactionsService;
    private readonly IBackupWriter _backupWriter;
    private readonly IAppExporter _appExporter;
    private readonly IStatementBuilder _statementBuilder;
    private readonly IStatementPeriods _statementPeriods;
    private readonly IReportDocumentBuilder _reportDocumentBuilder;
    private readonly IReviewService _reviewService;
    private readonly INetWorthService _netWorthService;
    private readonly IEmergencyPackStore _emergencyPackStore;
    private readonly IEmergencyPackBuilder _emergencyPackBuilder;
    private readonly TimeProvider _timeProvider;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ExportsService> _logger;

    /// <param name="transactionsService">Gives the transactions.</param>
    /// <param name="backupWriter">Writes the backup.</param>
    /// <param name="appExporter">Makes the file that takes everything to another app.</param>
    /// <param name="statementBuilder">Builds the statement.</param>
    /// <param name="statementPeriods">Works out the statement's months.</param>
    /// <param name="reportDocumentBuilder">Builds the report's PDF.</param>
    /// <param name="reviewService">Gives the monthly review.</param>
    /// <param name="netWorthService">Gives the net worth and its projection.</param>
    /// <param name="emergencyPackStore">Keeps what the user adds to their "if something happens to me" pack.</param>
    /// <param name="emergencyPackBuilder">Gathers what goes in the pack.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="logger">Its logger.</param>
    public ExportsService(ITransactionsService transactionsService, IBackupWriter backupWriter,
        IAppExporter appExporter, IStatementBuilder statementBuilder, IStatementPeriods statementPeriods,
        IReportDocumentBuilder reportDocumentBuilder, IReviewService reviewService, INetWorthService netWorthService,
        IEmergencyPackStore emergencyPackStore, IEmergencyPackBuilder emergencyPackBuilder, TimeProvider timeProvider,
        ICurrentUser currentUser, ILogger<ExportsService> logger)
    {
        _currentUser = currentUser;
        _logger = logger;
        _transactionsService = transactionsService;
        _backupWriter = backupWriter;
        _appExporter = appExporter;
        _statementBuilder = statementBuilder;
        _statementPeriods = statementPeriods;
        _reportDocumentBuilder = reportDocumentBuilder;
        _reviewService = reviewService;
        _netWorthService = netWorthService;
        _emergencyPackStore = emergencyPackStore;
        _emergencyPackBuilder = emergencyPackBuilder;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task WriteTransactionsCsvAsync(FilterTransactions filter, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(destination);

        await TransactionCsv.WriteAsync(_transactionsService.GetAllTransactionsAsync(filter, cancellationToken),
            destination, _timeProvider.LocalTimeZone, cancellationToken);

        _logger.LogExported(_currentUser.UserId, "transactions as CSV");
    }

    /// <inheritdoc/>
    public async Task WriteBackupAsync(ExportBackup backup, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(backup);

        await _backupWriter.WriteAsync(destination, backup, cancellationToken);
        _logger.LogExported(_currentUser.UserId, WhatWasBackedUp(backup));
    }

    /// <inheritdoc/>
    public Task<AppExportSummary> GetAppExportSummaryAsync(OtherApp app, CancellationToken cancellationToken) =>
        _appExporter.SummariseAsync(app, cancellationToken);

    /// <inheritdoc/>
    public async Task WriteAppExportAsync(OtherApp app, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        await _appExporter.WriteAsync(app, destination, cancellationToken);
        _logger.LogExported(_currentUser.UserId, $"everything for {OtherAppNames.Of(app)}");
    }

    /// <summary>
    /// What was exported, for the log, e.g. <c>a password protected backup with documents</c>.
    /// </summary>
    /// <param name="backup">How the backup was made.</param>
    private static string WhatWasBackedUp(ExportBackup backup)
    {
        string what = "a backup";

        if (backup.Password is not null)
        {
            what = "a password protected backup";
        }

        if (backup.IncludeDocuments)
        {
            return $"{what} with documents";
        }

        return what;
    }

    /// <inheritdoc/>
    public Task<List<PayPeriod>> GetStatementPeriodsAsync(CancellationToken cancellationToken) =>
        _statementPeriods.GetAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task WriteStatementAsync(int year, int month, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        Statement statement = await _statementBuilder.BuildAsync(year, month, cancellationToken);

        // QuestPDF writes synchronously, which an HTTP response refuses, so it's made whole then written
        byte[] pdf = new StatementDocument(statement, _timeProvider.LocalTimeZone).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a statement");
    }

    /// <inheritdoc/>
    public async Task WriteReviewAsync(int year, int month, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        MonthlyReview review = await _reviewService.GetMonthAsync(year, month, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new ReviewDocument(review, _timeProvider.Today, _timeProvider.LocalTimeZone).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a monthly review");
    }

    /// <inheritdoc/>
    public async Task WriteNetWorthAsync(DateOnly? from, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        NetWorthHistory history = await _netWorthService.GetNetWorthAsync(from, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new NetWorthDocument(history, _timeProvider.Today).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a net worth");
    }

    /// <inheritdoc/>
    public async Task WriteProjectionAsync(ProjectionWhatIf whatIf, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        NetWorthProjection projection = await _netWorthService.GetProjectionAsync(whatIf, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new ProjectionDocument(projection, whatIf, _timeProvider.Today).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a net worth projection");
    }

    /// <inheritdoc/>
    public async Task WriteYearReviewAsync(int year, bool taxYear, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        YearInReview yearInReview = await _reviewService.GetYearAsync(year, taxYear, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new YearReviewDocument(yearInReview, _timeProvider.Today).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a year in review");
    }

    /// <inheritdoc/>
    public async Task WriteReportAsync(ExportReport report, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        ReportContent content = await _reportDocumentBuilder.BuildAsync(report, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new ReportDocument(content).GeneratePdf();
        await destination.WriteAsync(pdf, cancellationToken);
        _logger.LogExported(_currentUser.UserId, "a report");
    }

    /// <inheritdoc/>
    public Task<EmergencyPack> GetEmergencyPackAsync(CancellationToken cancellationToken) =>
        _emergencyPackStore.GetAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<EmergencyPack> SaveEmergencyPackAsync(SaveEmergencyPack pack, CancellationToken cancellationToken) =>
        _emergencyPackStore.SaveAsync(pack, cancellationToken);

    /// <inheritdoc/>
    public async Task WriteEmergencyPackAsync(ExportEmergencyPack pack, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(destination);

        DateOnly today = _timeProvider.Today;
        EmergencyPackContent content = await _emergencyPackBuilder.BuildAsync(today, cancellationToken);

        // Made whole then written, as for the statement
        byte[] pdf = new EmergencyPackDocument(content).GeneratePdf();

        // The zip is written to memory first, as an HTTP response refuses the synchronous writes it makes on closing
        using MemoryStream buffer = new();

        await using (ZipArchive archive = new(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            BackupZip zip = new(archive, pack.Password);

            await using Stream entry = await zip.OpenEntryAsync(ExportFileNames.EmergencyPackPdf,
                CompressionLevel.Optimal, cancellationToken);

            await entry.WriteAsync(pdf, cancellationToken);
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(destination, cancellationToken);
        await _emergencyPackStore.MadeAsync(today, cancellationToken);

        // Never what's in it, only that it was made
        _logger.LogExported(_currentUser.UserId, WhichPack(pack));
    }

    /// <summary>
    /// What the log says was made, without saying what's in it.
    /// </summary>
    /// <param name="pack">The request.</param>
    private static string WhichPack(ExportEmergencyPack pack)
    {
        if (pack.Password is not null)
        {
            return "a password protected emergency pack";
        }

        return "an emergency pack";
    }
}
