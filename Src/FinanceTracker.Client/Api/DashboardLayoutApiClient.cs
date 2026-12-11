using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IDashboardLayoutService"/> over <see cref="ApiRoutes.DashboardLayout"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IDashboardLayoutService>]
public sealed class DashboardLayoutApiClient : IDashboardLayoutService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public DashboardLayoutApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<DashboardCards> GetLayoutAsync(CancellationToken cancellationToken) =>
        await _http.GetFromJsonAsync<DashboardCards>(ApiRoutes.DashboardLayout, ApiJson.Options, cancellationToken) ??
        new DashboardCards();

    /// <inheritdoc/>
    public async Task<DashboardCards> SaveLayoutAsync(DashboardCards layout, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(ApiRoutes.DashboardLayout, layout,
            ApiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.ReadRequiredJsonAsync<DashboardCards>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ResetLayoutAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync(ApiRoutes.DashboardLayout, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
