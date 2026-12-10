using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Client.Api;

/// <summary>
/// <see cref="IDocumentsService"/> over <see cref="ApiRoutes.Documents"/>, and a transaction's documents under
/// <see cref="ApiRoutes.Transactions"/>.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Client)]
[Scoped<IDocumentsService>]
public sealed class DocumentsApiClient : IDocumentsService
{
    private const string TooBig = "A document can be up to 10 MB.";

    private readonly HttpClient _http;

    /// <param name="httpClientFactory">Makes the API's client.</param>
    public DocumentsApiClient(IHttpClientFactory httpClientFactory) =>
        _http = httpClientFactory.CreateClient(ApiClientRegistration.HttpClientName);

    /// <inheritdoc/>
    public async Task<List<Document>> GetDocumentsAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await _http.GetAsync(TransactionDocuments(transactionId), cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<List<Document>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Document> AddDocumentAsync(Guid transactionId, DocumentKind kind, string fileName,
        Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Not sent at all when it's known to be too big, as the server stops reading partway
        if (content.CanSeek && content.Length - content.Position > Document.MaxSize)
        {
            throw new RuleBrokenException(TooBig);
        }

        using HttpRequestMessage request = new(HttpMethod.Post, $"{TransactionDocuments(transactionId)}?kind={kind}")
        {
            Content = new StreamContent(content)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add(ApiHeaders.FileName, Uri.EscapeDataString(fileName));

        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);

        // The server stops reading a body past the largest a document can be
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            throw new RuleBrokenException(TooBig);
        }

        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Document>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<DocumentedTransaction>> GetDocumentedTransactionsAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(ApiRoutes.Documents, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<List<DocumentedTransaction>>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Document> ChangeDocumentKindAsync(Guid documentId, ChangeDocumentKind request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.PutAsJsonAsync($"{ApiRoutes.Documents}/{documentId}/kind",
            request, ApiJson.Options, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Document>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Document> GetDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Documents}/{documentId}",
            cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        return await response.ReadRequiredJsonAsync<Document>(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task WriteDocumentFileAsync(Guid documentId, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using HttpResponseMessage response = await _http.GetAsync($"{ApiRoutes.Documents}/{documentId}/file",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
        await response.Content.CopyToAsync(destination, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync($"{ApiRoutes.Documents}/{documentId}",
            cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);
    }

    /// <summary>
    /// Where a transaction's documents are.
    /// </summary>
    /// <param name="transactionId">The transaction.</param>
    private static string TransactionDocuments(Guid transactionId) =>
        $"{ApiRoutes.Transactions}/{transactionId}/documents";
}
