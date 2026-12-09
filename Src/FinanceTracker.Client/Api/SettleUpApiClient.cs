using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="ISettleUpService"/> over the API.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<ISettleUpService>]
public sealed class SettleUpApiClient : ISettleUpService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public SettleUpApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<SettleUpPerson> GetPeopleAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<SettleUpPerson>(ApiRoutes.SettleUp, cancellationToken);

    /// <inheritdoc/>
    public async Task<SettleUpPerson> SettleAsync(Guid householdMemberId, RecordSettlement request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync(
            $"{ApiRoutes.SettleUp}/{householdMemberId}/settlements", request, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<SettleUpPerson>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task RemoveSettlementAsync(Guid settlementId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync(
            $"{ApiRoutes.SettleUp}/settlements/{settlementId}", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DismissPaymentAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsync(
            $"{ApiRoutes.SettleUp}/payments/{transactionId}/dismiss", null, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }
}
