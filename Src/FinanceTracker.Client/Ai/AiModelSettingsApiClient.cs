using System.Net.Http.Json;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Api;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// <see cref="IAiModelSettingsService"/> in the browser, calling the server. Here for the same reason as
/// <see cref="AiApiClient"/>.
/// </summary>
public sealed class AiModelSettingsApiClient : IAiModelSettingsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client that calls the server.</param>
    public AiModelSettingsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<AiModelSettings> GetSettingsAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<AiModelSettings>(AiRoutes.ModelSettings, AiJson.Options, cancellationToken))!;

    /// <inheritdoc/>
    public async Task<AiModelSettings> SaveSettingsAsync(SaveAiModelSettings settings,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync(AiRoutes.ModelSettings, settings, AiJson.Options, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AiModelSettings>(AiJson.Options, cancellationToken))!;
    }
}
