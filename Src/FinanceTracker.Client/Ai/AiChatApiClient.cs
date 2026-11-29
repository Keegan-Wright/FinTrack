#if FINTRACK_AI
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Client.Api;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// <see cref="IAiChatService"/> in the browser, calling the server and reading its answer as it streams in. Here for
/// the same reason as <see cref="AiApiClient"/>. Only built with FinTrackAi=true.
/// </summary>
public sealed class AiChatApiClient : IAiChatService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the client that calls the server.</param>
    public AiChatApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">The question couldn't be asked, its status says why.</exception>
    public async IAsyncEnumerable<AiChatUpdate> AskAsync(AskAi ask,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, AiRoutes.Chat);
        request.Content = JsonContent.Create(ask);
        using HttpResponseMessage response = await _http.SendAsync(request,
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        SseParser<AiChatUpdate?> parser = SseParser.Create(stream,
            static (_, data) => JsonSerializer.Deserialize<AiChatUpdate>(data, JsonSerializerOptions.Web));
        await foreach (SseItem<AiChatUpdate?> item in parser.EnumerateAsync(cancellationToken))
        {
            if (item.Data is { } update)
            {
                yield return update;
            }
        }
    }
}
#endif
