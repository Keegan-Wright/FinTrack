using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the export API.
/// </summary>
public static class ExportEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IExportsService"/> at <see cref="ApiRoutes.Exports"/>, each export streamed as a file download.
        /// </summary>
        public RouteGroupBuilder MapExportEndpoints()
        {
            RouteGroupBuilder exports = api.MapGroup(ApiRoutes.Exports);

            // POST so the filters go in the body, as the transactions search sends them
            exports.MapPost("transactions", (FilterTransactions request, IExportsService service,
                    TimeProvider timeProvider, CancellationToken cancellationToken) =>
                TypedResults.Stream(
                    stream => service.WriteTransactionsCsvAsync(request, stream, cancellationToken),
                    "text/csv; charset=utf-8", ExportFileNames.Transactions(timeProvider.GetLocalNow())));

            // A zip of everything the user has, see IExportsService.WriteBackupAsync. POST so a password goes in the
            // body, as a URL ends up in logs and traces
            exports.MapPost("backup", (ExportBackup request, IExportsService service, TimeProvider timeProvider,
                        CancellationToken cancellationToken) =>
                    TypedResults.Stream(stream => service.WriteBackupAsync(request, stream, cancellationToken),
                        "application/zip", ExportFileNames.Backup(timeProvider.GetLocalNow())))
                .Validated<ExportBackup>();

            // What would move to another app, GET app/actual/summary, and the zip that moves it, see
            // IExportsService.WriteAppExportAsync
            exports.MapGet("app/{app}/summary", async Task<Results<Ok<AppExportSummary>, NotFound>> (OtherApp app,
                IExportsService exportsService, CancellationToken cancellationToken) =>
            {
                if (!Enum.IsDefined(app))
                {
                    return TypedResults.NotFound();
                }

                return TypedResults.Ok(await exportsService.GetAppExportSummaryAsync(app, cancellationToken));
            });

            exports.MapGet("app/{app}", Results<PushStreamHttpResult, NotFound> (OtherApp app,
                IExportsService exportsService, TimeProvider timeProvider, CancellationToken cancellationToken) =>
            {
                if (!Enum.IsDefined(app))
                {
                    return TypedResults.NotFound();
                }

                return TypedResults.Stream(stream => exportsService.WriteAppExportAsync(app, stream,
                        cancellationToken),
                    "application/zip", ExportFileNames.App(app, timeProvider.GetLocalNow()));
            });

            // The periods there's a statement for, see IExportsService.GetStatementPeriodsAsync
            exports.MapGet("statement/periods", async Task<Ok<List<PayPeriod>>> (IExportsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetStatementPeriodsAsync(cancellationToken)));

            // A PDF of the pay period named after the month, see IExportsService.WriteStatementAsync
            exports.MapGet("statement/{year:int:range(2000,2100)}/{month:int:range(1,12)}", (int year, int month,
                    IExportsService service, CancellationToken cancellationToken) =>
                TypedResults.Stream(stream => service.WriteStatementAsync(year, month, stream, cancellationToken),
                    "application/pdf", ExportFileNames.Statement(year, month)));

            // The monthly review as a PDF, see IExportsService.WriteReviewAsync
            exports.MapGet("review/{year:int:range(2000,2100)}/{month:int:range(1,12)}", (int year, int month,
                    IExportsService exportsService, CancellationToken cancellationToken) =>
                TypedResults.Stream(stream => exportsService.WriteReviewAsync(year, month, stream, cancellationToken),
                    "application/pdf", ExportFileNames.Review(year, month)));

            // The year in review as a PDF, see IExportsService.WriteYearReviewAsync
            exports.MapGet("year-review/{year:int:range(2000,2100)}", (int year, bool? taxYear,
                    IExportsService exportsService, CancellationToken cancellationToken) =>
                TypedResults.Stream(stream => exportsService.WriteYearReviewAsync(year, taxYear == true, stream,
                        cancellationToken),
                    "application/pdf", ExportFileNames.YearReview(year, taxYear == true)));

            // The net worth as a PDF, GET net-worth?from=2026-06-21 for the range chosen, see
            // IExportsService.WriteNetWorthAsync
            exports.MapGet("net-worth", (DateOnly? from, IExportsService exportsService, TimeProvider timeProvider,
                    CancellationToken cancellationToken) =>
                TypedResults.Stream(stream => exportsService.WriteNetWorthAsync(from, stream, cancellationToken),
                    "application/pdf", ExportFileNames.NetWorth(timeProvider.GetLocalNow())));

            // The net worth projection as a PDF, GET projection?extraMonthlySaving=200&yearsLater=2 with a what if
            exports.MapGet("projection", Results<PushStreamHttpResult, ProblemHttpResult> (
                    IExportsService exportsService, TimeProvider timeProvider, CancellationToken cancellationToken,
                    decimal extraMonthlySaving = 0, int yearsLater = 0) =>
                {
                    ProjectionWhatIf whatIf = new()
                    {
                        ExtraMonthlySaving = extraMonthlySaving,
                        YearsLater = yearsLater
                    };

                    if (!whatIf.IsWithinLimits)
                    {
                        return TypedResults.Problem("That what if is too far either way.",
                            statusCode: StatusCodes.Status400BadRequest);
                    }

                    return TypedResults.Stream(stream => exportsService.WriteProjectionAsync(whatIf, stream,
                            cancellationToken),
                        "application/pdf", ExportFileNames.Projection(timeProvider.GetLocalNow()));
                });

            // A PDF of a report on the reports page for its filters, POST as the filters go in the body
            exports.MapPost("report", (ExportReport request, IExportsService service, TimeProvider timeProvider,
                    CancellationToken cancellationToken) =>
                TypedResults.Stream(stream => service.WriteReportAsync(request, stream, cancellationToken),
                    "application/pdf", ExportFileNames.Report(request.Breakdown, timeProvider.GetLocalNow())))
                .Validated<ExportReport>();

            // The people to contact and free text the user adds to their "if something happens to me" pack
            exports.MapGet("pack", async Task<Ok<EmergencyPack>> (IExportsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetEmergencyPackAsync(cancellationToken)));

            exports.MapPut("pack", async Task<Ok<EmergencyPack>> (SaveEmergencyPack request, IExportsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SaveEmergencyPackAsync(request, cancellationToken)))
                .Validated<SaveEmergencyPack>();

            // The pack as a zip. POST so a password goes in the body, as for the backup
            exports.MapPost("pack/download", (ExportEmergencyPack request, IExportsService service,
                        TimeProvider timeProvider, CancellationToken cancellationToken) =>
                    TypedResults.Stream(stream => service.WriteEmergencyPackAsync(request, stream, cancellationToken),
                        "application/zip", ExportFileNames.EmergencyPack(timeProvider.GetLocalNow())))
                .Validated<ExportEmergencyPack>();

            return api;
        }
    }
}
