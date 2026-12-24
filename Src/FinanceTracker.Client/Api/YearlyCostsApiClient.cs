using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IYearlyCostsService"/> over <see cref="ApiRoutes.YearlyCosts"/>. The API's 404s come back as the
/// <see cref="FinanceTracker.Contracts.NotFoundException"/> the interface documents.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IYearlyCostsService>]
public sealed class YearlyCostsApiClient : IYearlyCostsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public YearlyCostsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public Task<YearlyCosts> GetYearlyCostsAsync(CancellationToken cancellationToken) =>
        GetYearlyCostsAsync(ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<YearlyCosts> GetYearlyCostsAsync(bool ignoreView, CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<YearlyCosts>($"{ApiRoutes.YearlyCosts}?ignoreView={ignoreView}",
            ApiJson.Options, cancellationToken)
        ?? new YearlyCosts();

    /// <inheritdoc/>
    public async Task<YearlyCosts> SetBillGoalAsync(Guid billId, SaveYearlyCostGoal goal,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.YearlyCosts}/bills/{billId}/goal", goal, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<YearlyCosts>(cancellationToken);
    }
}
