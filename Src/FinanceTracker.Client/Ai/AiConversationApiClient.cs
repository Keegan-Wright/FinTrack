using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Client.Api;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// <see cref="IAiConversationService"/> in the browser.
/// </summary>
public sealed class AiConversationApiClient : IAiConversationService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client that calls the server.</param>
    public AiConversationApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<AiConversationSummary>> GetConversationsAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<List<AiConversationSummary>>(AiRoutes.Conversations, AiJson.Options,
            cancellationToken))!;

    /// <inheritdoc/>
    public async Task<AiConversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(Path(id), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AiConversation>(AiJson.Options, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> RenameConversationAsync(Guid id, RenameAiConversation rename,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync(Path(id), rename, AiJson.Options,
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    /// <inheritdoc/>
    public Task<bool> DeleteConversationAsync(Guid id, CancellationToken cancellationToken) =>
        _http.DeleteIfFoundAsync(Path(id), cancellationToken);

    /// <inheritdoc/>
    public async Task DeleteAllConversationsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync(AiRoutes.Conversations, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// A conversation's address.
    /// </summary>
    /// <param name="id">The conversation.</param>
    private static string Path(Guid id) => $"{AiRoutes.Conversations}/{id}";
}
