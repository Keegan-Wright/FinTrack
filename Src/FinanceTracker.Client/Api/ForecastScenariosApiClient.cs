using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IForecastScenariosService"/> over <see cref="ApiRoutes.ForecastScenarios"/>. The API's 404s come back as
/// the <see cref="FinanceTracker.Contracts.NotFoundException"/> the interface documents.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IForecastScenariosService>]
public sealed class ForecastScenariosApiClient : IForecastScenariosService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public ForecastScenariosApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<ForecastScenario> GetScenariosAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<ForecastScenario>(ApiRoutes.ForecastScenarios, cancellationToken);

    /// <inheritdoc/>
    public async Task<ForecastScenario> AddScenarioAsync(SaveForecastScenario scenario,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(ApiRoutes.ForecastScenarios, scenario,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<ForecastScenario>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ForecastScenario> UpdateScenarioAsync(Guid id, SaveForecastScenario scenario,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.ForecastScenarios}/{id}",
            scenario, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<ForecastScenario>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteScenarioAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.DeleteAsync($"{ApiRoutes.ForecastScenarios}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }
}
