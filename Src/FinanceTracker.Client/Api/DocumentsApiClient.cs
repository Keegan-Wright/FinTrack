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
    public Task<Document> AddDocumentAsync(Guid transactionId, DocumentKind kind, string fileName, Stream content,
        CancellationToken cancellationToken) =>
        UploadAsync(TransactionDocuments(transactionId), kind, fileName, content, cancellationToken);

    /// <inheritdoc/>
    public async Task<List<Document>> GetRenewalDocumentsAsync(Guid renewalId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(RenewalDocuments(renewalId), cancellationToken);
        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<List<Document>>(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Document> AddRenewalDocumentAsync(Guid renewalId, DocumentKind kind, string fileName, Stream content,
        CancellationToken cancellationToken) =>
        UploadAsync(RenewalDocuments(renewalId), kind, fileName, content, cancellationToken);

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
    /// Sends a file to <paramref name="documentsRoute"/>, a transaction's or a renewal's documents, as the body.
    /// </summary>
    /// <param name="documentsRoute">Where its documents are.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="fileName">What the file is called.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Document> UploadAsync(string documentsRoute, DocumentKind kind, string fileName,
        Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Not sent at all when it's known to be too big, as the server stops reading partway
        if (content.CanSeek && content.Length - content.Position > FileUploads.MaxSize)
        {
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        using HttpRequestMessage request = new(HttpMethod.Post, $"{documentsRoute}?kind={kind}")
        {
            Content = new StreamContent(content)
        };

        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add(ApiHeaders.FileName, Uri.EscapeDataString(fileName));

        using HttpResponseMessage response = await _http.SendAsync(request, cancellationToken);

        // The server stops reading a body past the largest a document can be
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            throw new RuleBrokenException(FileUploads.TooBig);
        }

        await response.EnsureFoundAsync(cancellationToken);

        return await response.ReadRequiredJsonAsync<Document>(cancellationToken);
    }

    /// <summary>
    /// Where a transaction's documents are.
    /// </summary>
    /// <param name="transactionId">The transaction.</param>
    private static string TransactionDocuments(Guid transactionId) =>
        $"{ApiRoutes.Transactions}/{transactionId}/documents";

    /// <summary>
    /// Where renewal <paramref name="renewalId"/>'s documents are.
    /// </summary>
    /// <param name="renewalId">The renewal.</param>
    private static string RenewalDocuments(Guid renewalId) => $"{ApiRoutes.Renewals}/{renewalId}/documents";
}
