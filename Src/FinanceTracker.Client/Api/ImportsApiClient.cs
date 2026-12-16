using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IImportsService"/> over <see cref="ApiRoutes.Imports"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IImportsService>]
public sealed class ImportsApiClient : IImportsService
{
    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public ImportsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<ImportAccount>> GetImportAccountsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Imports}/accounts", cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<List<ImportAccount>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ImportPreview> PreviewImportAsync(Guid accountId, string fileName, Stream content,
        ImportOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Not sent at all when it's known to be too big, as the server stops reading partway
        if (content.CanSeek && content.Length - content.Position > FileUploads.MaxSize)
        {
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        using HttpRequestMessage request = new(HttpMethod.Post, $"{ApiRoutes.Imports}/preview?accountId={accountId}")
        {
            Content = new StreamContent(content)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add(ApiHeaders.FileName, Uri.EscapeDataString(fileName));

        if (options is not null)
        {
            string json = JsonSerializer.Serialize(options, ApiJson.Options);
            request.Headers.Add(ApiHeaders.ImportOptions, Uri.EscapeDataString(json));
        }

        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);

        // The server stops reading a body past the largest a file can be
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<ImportPreview>(cancellationToken);
    }
}
