using System.Net.Http.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IRenewalsService"/> over <see cref="ApiRoutes.Renewals"/>. The API's 404s come back as the
/// <see cref="NotFoundException"/> the interface documents, and its 422s as a <see cref="RuleBrokenException"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IRenewalsService>]
public sealed class RenewalsApiClient : IRenewalsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public RenewalsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<Renewal>> GetRenewalsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.Renewals, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<List<Renewal>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Renewal> GetRenewalAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Renewals}/{id}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Renewal>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Renewal> AddRenewalAsync(SaveRenewal renewal, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(ApiRoutes.Renewals, renewal,
            ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Renewal>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Renewal> UpdateRenewalAsync(Guid id, SaveRenewal renewal, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Renewals}/{id}", renewal,
            ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Renewal>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Renewal> RenewAsync(Guid id, RenewRenewal renew, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.Renewals}/{id}/renew", renew,
            ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Renewal>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteRenewalAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Renewals}/{id}",
            cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
    }
}
