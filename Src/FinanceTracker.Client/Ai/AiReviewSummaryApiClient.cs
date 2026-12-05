using System.Net.Http.Json;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Client.Api;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// <see cref="IAiReviewSummaryService"/> in the browser, calling the server.
/// </summary>
public sealed class AiReviewSummaryApiClient : IAiReviewSummaryService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client the API is called through.</param>
    public AiReviewSummaryApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<AiReviewSummary> WriteAsync(WriteReviewSummary write, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.PostAsJsonAsync(AiRoutes.ReviewSummary, write, AiJson.Options, cancellationToken);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AiReviewSummary>(AiJson.Options, cancellationToken))!;
    }
}
