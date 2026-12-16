using System.Text.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the imports API.
/// </summary>
public static class ImportEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IImportsService"/> at <see cref="ApiRoutes.Imports"/>. An account the user can't import into
        /// answers 404. A file that can't be imported answers 422 with the reason.
        /// </summary>
        public RouteGroupBuilder MapImportEndpoints()
        {
            RouteGroupBuilder imports = api.MapGroup(ApiRoutes.Imports);

            imports.MapGet("accounts", async Task<Ok<List<ImportAccount>>> (IImportsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetImportAccountsAsync(cancellationToken)));

            // The file is the body, as sent, its name and how it reads in headers. Not a form, which would be read
            // whole before its size could be checked
            imports.MapPost("preview", async Task<Ok<ImportPreview>> (Guid accountId, HttpRequest request,
                    IImportsService service, CancellationToken cancellationToken) =>
                {
                    // Refused before any of it's read when it says how big it is
                    if (request.ContentLength > FileUploads.MaxSize)
                    {
                        throw new DomainRuleException(FileUploads.TooBig);
                    }

                    string fileName = Uri.UnescapeDataString(request.Headers[ApiHeaders.FileName].ToString());
                    ImportOptions? options = ReadOptions(request);

                    return TypedResults.Ok(await service.PreviewImportAsync(accountId, fileName, request.Body,
                        options, cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            return api;
        }
    }

    /// <summary>
    /// How the file reads, from <see cref="ApiHeaders.ImportOptions"/>, null when it's left out.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <exception cref="DomainRuleException">The header isn't options.</exception>
    private static ImportOptions? ReadOptions(HttpRequest request)
    {
        string header = request.Headers[ApiHeaders.ImportOptions].ToString();

        if (header.Length == 0)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ImportOptions>(Uri.UnescapeDataString(header), ApiJson.Options);
        }
        catch (JsonException)
        {
            throw new DomainRuleException("How the file reads can't be understood.");
        }
    }
}
