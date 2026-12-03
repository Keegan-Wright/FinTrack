using System.Net.Http.Json;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Api;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// <see cref="IAiModelService"/> in the browser, calling the server.
/// </summary>
public sealed class AiModelApiClient : IAiModelService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client that calls the server.</param>
    public AiModelApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<AiModels> GetModelsAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<AiModels>(AiRoutes.Models, AiJson.Options, cancellationToken))!;

    /// <inheritdoc/>
    public async Task<AiModels> ChangeModelAsync(ChangeAiModel change, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PutAsJsonAsync(AiRoutes.ChosenModel, change, AiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AiModels>(AiJson.Options, cancellationToken))!;
    }
}
