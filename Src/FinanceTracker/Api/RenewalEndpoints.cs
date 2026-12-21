using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the renewal API.
/// </summary>
public static class RenewalEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IRenewalsService"/> at <see cref="ApiRoutes.Renewals"/>, and the documents kept with each. Ids
        /// the user can't see, or can't change when changing one, answer 404. Renewing on a day after today, or a file
        /// a document can't be, answers 422.
        /// </summary>
        public RouteGroupBuilder MapRenewalEndpoints()
        {
            RouteGroupBuilder renewals = api.MapGroup(ApiRoutes.Renewals)
                .ReadableWithToken();

            renewals.MapGet(string.Empty, async Task<Ok<List<Renewal>>> (IRenewalsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetRenewalsAsync(cancellationToken)));

            renewals.MapGet("{id:guid}", async Task<Ok<Renewal>> (Guid id, IRenewalsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetRenewalAsync(id, cancellationToken)));

            renewals.MapPost(string.Empty, async Task<Ok<Renewal>> (SaveRenewal request, IRenewalsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddRenewalAsync(request, cancellationToken)))
                .Validated<SaveRenewal>();

            renewals.MapPut("{id:guid}", async Task<Ok<Renewal>> (Guid id, SaveRenewal request,
                        IRenewalsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateRenewalAsync(id, request, cancellationToken)))
                .Validated<SaveRenewal>();

            renewals.MapPost("{id:guid}/renew", async Task<Ok<Renewal>> (Guid id, RenewRenewal request,
                    IRenewalsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.RenewAsync(id, request, cancellationToken)));

            renewals.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IRenewalsService service,
                CancellationToken cancellationToken) =>
            {
                await service.DeleteRenewalAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            renewals.MapGet("{id:guid}/documents", async Task<Ok<List<Document>>> (Guid id,
                    IDocumentsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetRenewalDocumentsAsync(id, cancellationToken)));

            // As with a transaction's, the file is the body, its name in a header and what it is in ?kind=Other
            renewals.MapPost("{id:guid}/documents", async Task<Ok<Document>> (Guid id, DocumentKind kind,
                    HttpRequest request, IDocumentsService service, CancellationToken cancellationToken) =>
                {
                    // Refused before any of it's read when it says how big it is
                    if (request.ContentLength > FileUploads.MaxSize)
                    {
                        throw new DomainRuleException(FileUploads.TooBig);
                    }

                    string fileName = Uri.UnescapeDataString(request.Headers[ApiHeaders.FileName].ToString());

                    return TypedResults.Ok(await service.AddRenewalDocumentAsync(id, kind, fileName, request.Body,
                        cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            return api;
        }
    }
}
