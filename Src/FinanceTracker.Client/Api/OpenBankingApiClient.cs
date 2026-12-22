using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IOpenBankingService"/> over <see cref="ApiRoutes.OpenBanking"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IOpenBankingService>]
public sealed class OpenBankingApiClient : IOpenBankingService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public OpenBankingApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public IAsyncEnumerable<OpenBankingProvider> GetOpenBankingProvidersForClientAsync(
        CancellationToken cancellationToken) =>
        _http.GetStreamAsync<OpenBankingProvider>($"{ApiRoutes.OpenBanking}/providers", cancellationToken);

    /// <inheritdoc/>
    public Task<string> BuildAuthUrlAsync(ProviderSetupUrl setupProvider, CancellationToken cancellationToken) =>
        _http.PostReadAsync<ProviderSetupUrl, string>($"{ApiRoutes.OpenBanking}/auth-url", setupProvider,
            cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="RuleBrokenException">The sign in doesn't match or has expired, which the API answers 422.
    /// </exception>
    public async Task<bool> AddVendorViaAccessCodeAsync(AddVendor addVendor, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsJsonAsync($"{ApiRoutes.OpenBanking}/connections",
            addVendor, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<bool>(cancellationToken);
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<BankConnectionSummary> GetConnectionsAsync(CancellationToken cancellationToken) =>
        _http.GetStreamAsync<BankConnectionSummary>($"{ApiRoutes.OpenBanking}/connections", cancellationToken);

    /// <inheritdoc/>
    public Task<string> GetRenewalUrlAsync(Guid connectionId, OpenBankingAggregator aggregator,
        CancellationToken cancellationToken) =>
        _http.PostReadAsync<object?, string>(
            $"{ApiRoutes.OpenBanking}/connections/{connectionId}/authorisations/{aggregator}/renewal-url", null,
            cancellationToken);

    /// <inheritdoc/>
    public async Task ChangeSyncAsync(Guid connectionId, ChangeConnectionSync change,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.OpenBanking}/connections/{connectionId}/sync", change, ApiJson.Options, cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
    }

#if DEBUG
    /// <inheritdoc/>
    public async Task MoveTestConsentEndAsync(Guid connectionId, MoveTestConsentEnd change,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(
            $"{ApiRoutes.OpenBanking}/connections/{connectionId}/test-consent-end", change, ApiJson.Options,
            cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
    }

#endif
    /// <inheritdoc/>
    public async Task<BankConnectionRemoved> RemoveConnectionAsync(Guid connectionId,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.DeleteAsync($"{ApiRoutes.OpenBanking}/connections/{connectionId}", cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<BankConnectionRemoved>(cancellationToken);
    }
}
