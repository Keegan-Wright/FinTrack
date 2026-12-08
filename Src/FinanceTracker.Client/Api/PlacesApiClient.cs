using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IPlacesService"/> over <see cref="ApiRoutes.Places"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IPlacesService>]
public sealed class PlacesApiClient : IPlacesService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public PlacesApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<KnownPlaces> GetKnownPlacesAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<KnownPlaces>(ApiRoutes.Places, ApiJson.Options, cancellationToken)
        ?? throw new InvalidOperationException("The API gave no places.");

    /// <inheritdoc/>
    public IAsyncEnumerable<RenamedPlace> GetRenamedPlacesAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<RenamedPlace>($"{ApiRoutes.Places}/renamed", cancellationToken);

    /// <inheritdoc/>
    public async Task RenamePlaceAsync(RenamePlace request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Places}/name", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <inheritdoc/>
    public async Task ResetPlaceAsync(ResetPlace request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Places}/reset", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
