using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IBulkChangesService"/> over <see cref="ApiRoutes.Transactions"/>. The API's 404s come back as the
/// <see cref="Contracts.NotFoundException"/> the interface documents, and its 422s as
/// <see cref="Contracts.RuleBrokenException"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IBulkChangesService>]
public sealed class BulkChangesApiClient : IBulkChangesService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public BulkChangesApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<ChangedTransactions> ChangeAsync(ChangeTransactions request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Transactions}/changes",
            request, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<ChangedTransactions>(cancellationToken);
    }
}
