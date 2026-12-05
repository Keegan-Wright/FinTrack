using System.Globalization;
using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IReviewService"/> over the API.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IReviewService>]
public sealed class ReviewApiClient : IReviewService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client the API is called through.</param>
    public ReviewApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<MonthlyReview> GetMonthAsync(int year, int month, CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<MonthlyReview>(MonthPath(year, month), ApiJson.Options, cancellationToken)
        ?? new MonthlyReview();

    /// <inheritdoc/>
    public async Task<YearInReview> GetYearAsync(int year, bool taxYear, CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<YearInReview>(YearPath(year, taxYear), ApiJson.Options, cancellationToken)
        ?? new YearInReview();

    /// <summary>
    /// Where the review of a month is.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month.</param>
    public static string MonthPath(int year, int month) =>
        string.Create(CultureInfo.InvariantCulture, $"{ApiRoutes.Reviews}/month/{year}/{month}");

    /// <summary>
    /// Where the review of a year is.
    /// </summary>
    /// <param name="year">The year it starts in.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static string YearPath(int year, bool taxYear) => string.Create(CultureInfo.InvariantCulture,
        $"{ApiRoutes.Reviews}/year/{year}?taxYear={(taxYear ? "true" : "false")}");
}
