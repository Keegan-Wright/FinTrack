using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IPaydayAllocationService"/> over <see cref="ApiRoutes.PaydayAllocation"/>. The API's 404s come back as
/// the <see cref="Contracts.NotFoundException"/> the interface documents.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IPaydayAllocationService>]
public sealed class PaydayAllocationApiClient : IPaydayAllocationService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public PaydayAllocationApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> GetAllocationAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.PaydayAllocation, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<YourPaydayAllocation>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PaydayAllocationChoices> GetChoicesAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.GetAsync($"{ApiRoutes.PaydayAllocation}/choices", cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<PaydayAllocationChoices>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> SaveAllocationAsync(SavePaydayAllocation allocation,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(ApiRoutes.PaydayAllocation, allocation,
            ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<YourPaydayAllocation>(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> DeleteAllocationAsync(CancellationToken cancellationToken) =>
        _http.DeleteIfFoundAsync(ApiRoutes.PaydayAllocation, cancellationToken);

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> TickLineAsync(Guid lineId, TickPaydayLine tick,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.PaydayAllocation}/lines/{lineId}/tick", tick, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<YourPaydayAllocation>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> ChangeLineAmountAsync(Guid lineId, ChangePaydayLineAmount change,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.PaydayAllocation}/lines/{lineId}/amount", change, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<YourPaydayAllocation>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> TickTransferAsync(Guid transferId, TickPaydayLine tick,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.PaydayAllocation}/transfers/{transferId}/tick", tick, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<YourPaydayAllocation>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<SharedPaydayAllocation>> GetSharedWithYouAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.GetAsync($"{ApiRoutes.PaydayAllocation}/shared", cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.ReadRequiredJsonAsync<List<SharedPaydayAllocation>>(cancellationToken);
    }
}
