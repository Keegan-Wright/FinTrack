using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IForecastService"/> over <see cref="ApiRoutes.Forecast"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IForecastService>]
public sealed class ForecastApiClient : IForecastService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public ForecastApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<CashFlowForecast> GetForecastAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.Forecast, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<CashFlowForecast>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CashFlowForecast> ChangeKeepAtLeastAsync(ChangeKeepAtLeast change,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Forecast}/keep-at-least", change,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<CashFlowForecast>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<WhatIfResult> WhatIfAsync(TryWhatIf whatIf, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Forecast}/what-if", whatIf,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<WhatIfResult>(cancellationToken);
    }
}
