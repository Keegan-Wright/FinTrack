using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IMoneyOwedService"/> over <see cref="ApiRoutes.MoneyOwed"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IMoneyOwedService>]
public sealed class MoneyOwedApiClient : IMoneyOwedService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public MoneyOwedApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<OwedMoney> GetOwedAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<OwedMoney>(ApiRoutes.MoneyOwed, cancellationToken);

    /// <inheritdoc/>
    public async Task<OwedMoney> ExpectAsync(ExpectMoneyBack request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(ApiRoutes.MoneyOwed, request,
            ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<OwedMoney>(cancellationToken);
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<MoneyInChoice> GetMoneyInAsync(Guid id, CancellationToken cancellationToken) =>
        _http.GetStreamAsync<MoneyInChoice>($"{ApiRoutes.MoneyOwed}/{id}/money-in", cancellationToken);

    /// <inheritdoc/>
    public async Task TickOffAsync(Guid id, TickOffMoneyBack request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.MoneyOwed}/{id}/tick-off",
            request, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.MoneyOwed}/{id}",
            cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }
}
