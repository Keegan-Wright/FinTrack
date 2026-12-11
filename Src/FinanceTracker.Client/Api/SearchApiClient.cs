using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="ISearchService"/> over <see cref="ApiRoutes.Search"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<ISearchService>]
public sealed class SearchApiClient : ISearchService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public SearchApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<SearchName>> GetNamesAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<List<SearchName>>($"{ApiRoutes.Search}/names", ApiJson.Options,
            cancellationToken) ?? [];

    /// <inheritdoc/>
    public async Task<List<string>> GetRecentSearchesAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<List<string>>($"{ApiRoutes.Search}/recent", ApiJson.Options,
            cancellationToken) ?? [];

    /// <inheritdoc/>
    public async Task<List<string>> RememberSearchAsync(RememberSearch request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Search}/recent", request,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<List<string>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ClearRecentSearchesAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Search}/recent", cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
