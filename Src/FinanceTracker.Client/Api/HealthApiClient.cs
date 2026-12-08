using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IHealthService"/> over <see cref="ApiRoutes.Health"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IHealthService>]
public sealed class HealthApiClient : IHealthService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public HealthApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<HealthFigures> GetHealthAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<HealthFigures>(ApiRoutes.Health, ApiJson.Options, cancellationToken)
        ?? throw new InvalidOperationException("The API gave no health figures.");
}
