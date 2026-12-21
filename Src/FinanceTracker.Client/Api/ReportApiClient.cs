using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IReportService"/> over <see cref="ApiRoutes.Reports"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IReportService>]
public sealed class ReportApiClient : IReportService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public ReportApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<SpentInTimePeriodReport> GetSpentInTimePeriodReportAsync(FilterTransactions request,
        CancellationToken cancellationToken) =>
        _http.PostStreamAsync<FilterTransactions, SpentInTimePeriodReport>(
            $"{ApiRoutes.Reports}/spent-in-time-period", request, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<SpentInCategoryReport> GetCategoryBreakdownReportAsync(FilterTransactions request,
        CancellationToken cancellationToken) =>
        _http.PostStreamAsync<FilterTransactions, SpentInCategoryReport>($"{ApiRoutes.Reports}/category-breakdown",
            request, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<SpentInAccountReport> GetAccountBreakdownReportAsync(FilterTransactions request,
        CancellationToken cancellationToken) =>
        _http.PostStreamAsync<FilterTransactions, SpentInAccountReport>($"{ApiRoutes.Reports}/account-breakdown",
            request, cancellationToken);

    /// <inheritdoc/>
    public async Task<TagGroupReport> GetTagGroupReportAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/tag-groups", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<TagGroupReport>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CategoryTrendsReport> GetCategoryTrendsAsync(TrendCategories request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/category-trends",
            request, ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<CategoryTrendsReport>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CategoryComparison> GetCategoryComparisonAsync(CompareCategories request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/category-comparison",
            request, ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<CategoryComparison>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PlacesReport> GetPlacesAsync(FilterTransactions request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/places", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<PlacesReport>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SpendingCalendar> GetSpendingCalendarAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/spending-calendar",
            request, ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<SpendingCalendar>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<InflationReport> GetInflationAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Reports}/inflation", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<InflationReport>(cancellationToken);
    }
}
