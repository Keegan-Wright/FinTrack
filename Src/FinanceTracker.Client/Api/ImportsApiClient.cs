using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;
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
        using HttpRequestMessage request = FileRequest($"{ApiRoutes.Imports}/preview?accountId={accountId}", fileName,
            content, ApiHeaders.ImportOptions, options);

        using HttpResponseMessage response = await SendFileAsync(request, cancellationToken);

        return await response.ReadRequiredJsonAsync<ImportPreview>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ImportResult> ImportAsync(Guid accountId, string fileName, Stream content,
        ImportOptions? options, bool includePossible, CancellationToken cancellationToken)
    {
        string uri = $"{ApiRoutes.Imports}?accountId={accountId}&includePossible={includePossible}";

        using HttpRequestMessage request = FileRequest(uri, fileName, content, ApiHeaders.ImportOptions,
            options);

        using HttpResponseMessage response = await SendFileAsync(request, cancellationToken);

        return await response.ReadRequiredJsonAsync<ImportResult>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<AppImportPreview> PreviewAppImportAsync(string fileName, Stream content,
        AppImportOptions? options, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = FileRequest($"{ApiRoutes.Imports}/app/preview", fileName, content,
            ApiHeaders.AppImportOptions, options);

        using HttpResponseMessage response = await SendFileAsync(request, cancellationToken);

        return await response.ReadRequiredJsonAsync<AppImportPreview>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<AppImportResult> ImportFromAppAsync(string fileName, Stream content, AppImportOptions options,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = FileRequest($"{ApiRoutes.Imports}/app", fileName, content,
            ApiHeaders.AppImportOptions, options);

        using HttpResponseMessage response = await SendFileAsync(request, cancellationToken);

        return await response.ReadRequiredJsonAsync<AppImportResult>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<PastImport>> GetImportsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.Imports, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<List<PastImport>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task UndoImportAsync(Guid importId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Imports}/{importId}",
            cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
    }

#if DEBUG
    /// <inheritdoc/>
    public async Task CopyHistoryBackAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PostAsync($"{ApiRoutes.Imports}/test-history", null,
            cancellationToken);

        await response.EnsureFoundAsync(cancellationToken);
    }
#endif

    /// <summary>
    /// A request carrying the file as its body, its name and what was chosen for it in headers.
    /// </summary>
    /// <param name="uri">Where it's sent.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="optionsHeader">The header the choices go in.</param>
    /// <param name="options">What was chosen, null to leave it to the server.</param>
    /// <exception cref="RuleBrokenException">It's known to be too big, so isn't sent at all, as the server stops
    /// reading partway.</exception>
    /// <typeparam name="T">What the choices are.</typeparam>
    private static HttpRequestMessage FileRequest<T>(string uri, string fileName, Stream content,
        string optionsHeader, T? options) where T : class
    {
        ArgumentNullException.ThrowIfNull(content);

        if (content.CanSeek && content.Length - content.Position > FileUploads.MaxSize)
        {
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        HttpRequestMessage request = new(HttpMethod.Post, uri) { Content = new StreamContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add(ApiHeaders.FileName, Uri.EscapeDataString(fileName));

        if (options is not null)
        {
            string json = JsonSerializer.Serialize(options, ApiJson.Options);
            request.Headers.Add(optionsHeader, Uri.EscapeDataString(json));
        }

        return request;
    }

    /// <summary>
    /// Sends a request carrying a file, checking it was taken.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="RuleBrokenException">The server stopped reading it as too big.</exception>
    private async Task<HttpResponseMessage> SendFileAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);

        // The server stops reading a body past the largest a file can be
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            response.Dispose();
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        await response.EnsureFoundAsync(cancellationToken);

        return response;
    }
}
