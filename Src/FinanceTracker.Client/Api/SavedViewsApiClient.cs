using System.Net.Http.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="ISavedViewsService"/> over <see cref="ApiRoutes.SavedViews"/>. The API's 404s come back as the
/// <see cref="NotFoundException"/> the interface documents, and its 409s as <see cref="NameTakenException"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<ISavedViewsService>]
public sealed class SavedViewsApiClient : ISavedViewsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public SavedViewsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<SavedView>> GetSavedViewsAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<List<SavedView>>(ApiRoutes.SavedViews, ApiJson.Options, cancellationToken) ?? [];

    /// <inheritdoc/>
    public async Task<SavedView> AddSavedViewAsync(SaveSavedView view, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PostAsJsonAsync(ApiRoutes.SavedViews, view, ApiJson.Options, cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.SavedView, view.Name, cancellationToken);
        return await response.ReadRequiredJsonAsync<SavedView>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SavedView> UpdateSavedViewAsync(Guid id, SaveSavedView view,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.SavedViews}/{id}", view, ApiJson.Options, cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.SavedView, view.Name, cancellationToken);
        return await response.ReadRequiredJsonAsync<SavedView>(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> DeleteSavedViewAsync(Guid id, CancellationToken cancellationToken) =>
        _http.DeleteIfFoundAsync($"{ApiRoutes.SavedViews}/{id}", cancellationToken);

    /// <inheritdoc/>
    public async Task<SavedView> PinSavedViewAsync(Guid id, bool pinned, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await SendPinAsync($"{ApiRoutes.SavedViews}/{id}/pin", pinned,
            cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<SavedView>(cancellationToken);
    }

    /// <summary>
    /// Puts the pin, or deletes it.
    /// </summary>
    /// <param name="address">The view's pin.</param>
    /// <param name="pinned">Whether it's pinned.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<HttpResponseMessage> SendPinAsync(string address, bool pinned, CancellationToken cancellationToken)
    {
        if (pinned)
        {
            return _http.PutAsync(address, null, cancellationToken);
        }

        return _http.DeleteAsync(address, cancellationToken);
    }
}
