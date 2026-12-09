using System.Globalization;
using System.Net.Http.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IAssetsService"/> over <see cref="ApiRoutes.Assets"/>. The API's 404s come back as the
/// <see cref="NotFoundException"/> the interface documents, and its 422s as a <see cref="RuleBrokenException"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IAssetsService>]
public sealed class AssetsApiClient : IAssetsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public AssetsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<Asset> GetAssetsAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<Asset>(ApiRoutes.Assets, cancellationToken);

    /// <inheritdoc/>
    public async Task<Asset> GetAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Assets}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Asset>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> AddAssetAsync(NewAsset asset, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(ApiRoutes.Assets, asset, ApiJson.Options,
            cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.Asset, asset.Name, cancellationToken);
        return await response.ReadRequiredJsonAsync<Asset>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> UpdateAssetAsync(Guid id, SaveAsset asset, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.Assets}/{id}", asset, ApiJson.Options, cancellationToken);
        await response.EnsureNameFreeAsync(NameTakenException.Asset, asset.Name, cancellationToken);
        return await response.ReadRequiredJsonAsync<Asset>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Assets}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> SetValueAsync(Guid id, SetAssetValue value, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Assets}/{id}/values", value,
            ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Asset>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> RemoveValueAsync(Guid id, DateOnly on, CancellationToken cancellationToken)
    {
        string day = on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using HttpResponseMessage response =
            await _http.DeleteAsync($"{ApiRoutes.Assets}/{id}/values/{day}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Asset>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Transaction> PayIntoAssetAsync(Guid transactionId, PayIntoAsset payment,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync($"{ApiRoutes.Assets}/payments/{transactionId}", payment, ApiJson.Options,
                cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Transaction>(cancellationToken);
    }
}
