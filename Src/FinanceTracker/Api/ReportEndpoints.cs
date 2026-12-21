using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the report API.
/// </summary>
public static class ReportEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IReportService"/> at <see cref="ApiRoutes.Reports"/>.
        /// </summary>
        public RouteGroupBuilder MapReportEndpoints()
        {
            RouteGroupBuilder reports = api.MapGroup(ApiRoutes.Reports)
                .ReadableWithToken();

            reports.MapPost("spent-in-time-period", (FilterTransactions request, IReportService service,
                    CancellationToken cancellationToken) =>
                service.GetSpentInTimePeriodReportAsync(request, cancellationToken))
                .ReadsOnly();

            reports.MapPost("category-breakdown", (FilterTransactions request, IReportService service,
                    CancellationToken cancellationToken) =>
                service.GetCategoryBreakdownReportAsync(request, cancellationToken))
                .ReadsOnly();

            reports.MapPost("account-breakdown", (FilterTransactions request, IReportService service,
                    CancellationToken cancellationToken) =>
                service.GetAccountBreakdownReportAsync(request, cancellationToken))
                .ReadsOnly();

            reports.MapPost("tag-groups", async Task<Ok<TagGroupReport>> (FilterTransactions request,
                    IReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetTagGroupReportAsync(request, cancellationToken)))
                .ReadsOnly();

            reports.MapPost("category-trends", async Task<Ok<CategoryTrendsReport>> (TrendCategories request,
                        IReportService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.GetCategoryTrendsAsync(request, cancellationToken)))
                .Validated<TrendCategories>()
                .ReadsOnly();

            reports.MapPost("category-comparison", async Task<Ok<CategoryComparison>> (CompareCategories request,
                        IReportService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.GetCategoryComparisonAsync(request, cancellationToken)))
                .Validated<CompareCategories>()
                .ReadsOnly();

            reports.MapPost("places", async Task<Ok<PlacesReport>> (FilterTransactions request,
                    IReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetPlacesAsync(request, cancellationToken)))
                .ReadsOnly();

            reports.MapPost("spending-calendar", async Task<Ok<SpendingCalendar>> (FilterTransactions request,
                    IReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetSpendingCalendarAsync(request, cancellationToken)))
                .ReadsOnly();

            reports.MapPost("inflation", async Task<Ok<InflationReport>> (FilterTransactions request,
                    IReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetInflationAsync(request, cancellationToken)))
                .ReadsOnly();

            return api;
        }
    }
}
