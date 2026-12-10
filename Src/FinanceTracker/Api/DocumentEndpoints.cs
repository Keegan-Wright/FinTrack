using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the documents API.
/// </summary>
public static class DocumentEndpoints
{
    // Room past the largest document, so one just under it isn't cut off. The service refuses anything bigger itself
    private const long MaxUploadSize = Document.MaxSize + (64 * 1024);

    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IDocumentsService"/>: a transaction's documents under <see cref="ApiRoutes.Transactions"/>, and a
        /// document and its file at <see cref="ApiRoutes.Documents"/>. A transaction or document the user can't see, or
        /// can't change for an upload or delete, answers 404. A file that can't be a document answers 422 with the
        /// reason.
        /// </summary>
        public RouteGroupBuilder MapDocumentEndpoints()
        {
            RouteGroupBuilder transactions = api.MapGroup(ApiRoutes.Transactions)
                .ReadableWithToken();

            transactions.MapGet("{id:guid}/documents", async Task<Ok<List<Document>>> (Guid id,
                    IDocumentsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetDocumentsAsync(id, cancellationToken)));

            // The file is the body, as sent, its name in a header and what it is in ?kind=Receipt. Not a form, which
            // would be read whole before its size could be checked
            transactions.MapPost("{id:guid}/documents", async Task<Ok<Document>> (Guid id, DocumentKind kind,
                    HttpRequest request, IDocumentsService service, CancellationToken cancellationToken) =>
                {
                    // Refused before any of it's read when it says how big it is
                    if (request.ContentLength > Document.MaxSize)
                    {
                        throw new DomainRuleException("A document can be up to 10 MB.");
                    }

                    string fileName = Uri.UnescapeDataString(request.Headers[ApiHeaders.FileName].ToString());
                    return TypedResults.Ok(await service.AddDocumentAsync(id, kind, fileName, request.Body,
                        cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(MaxUploadSize));

            RouteGroupBuilder documents = api.MapGroup(ApiRoutes.Documents)
                .ReadableWithToken();

            // The Documents page, every transaction with documents or purchase dates
            documents.MapGet("", async Task<Ok<List<DocumentedTransaction>>> (IDocumentsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetDocumentedTransactionsAsync(cancellationToken)));

            documents.MapGet("{id:guid}", async Task<Ok<Document>> (Guid id, IDocumentsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetDocumentAsync(id, cancellationToken)));

            // Its media type is from the file's content when it was added, so the browser never guesses another. A
            // download, never shown in place on the app's own address
            documents.MapGet("{id:guid}/file", async Task<FileStreamHttpResult> (Guid id, IDocumentsService service,
                    CancellationToken cancellationToken) =>
                {
                    Document document = await service.GetDocumentAsync(id, cancellationToken);
                    MemoryStream content = new();
                    await service.WriteDocumentFileAsync(id, content, cancellationToken);
                    content.Position = 0;
                    return TypedResults.File(content, document.ContentType, document.FileName);
                });

            documents.MapPut("{id:guid}/kind", async Task<Ok<Document>> (Guid id, ChangeDocumentKind request,
                    IDocumentsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeDocumentKindAsync(id, request, cancellationToken)));

            documents.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IDocumentsService service,
                CancellationToken cancellationToken) =>
            {
                await service.DeleteDocumentAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
