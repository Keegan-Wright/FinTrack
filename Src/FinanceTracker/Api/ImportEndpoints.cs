using System.Text.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;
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
        /// <see cref="IImportsService"/> at <see cref="ApiRoutes.Imports"/>. An account the user can't import into, or
        /// an import that isn't theirs, answers 404. A file that can't be imported answers 422 with the reason.
        /// </summary>
        public RouteGroupBuilder MapImportEndpoints()
        {
            RouteGroupBuilder imports = api.MapGroup(ApiRoutes.Imports);

            imports.MapGet("accounts", async Task<Ok<List<ImportAccount>>> (IImportsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetImportAccountsAsync(cancellationToken)));

            imports.MapGet("", async Task<Ok<List<PastImport>>> (IImportsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetImportsAsync(cancellationToken)));

            // The file is the body, as sent, its name and how it reads in headers. Not a form, which would be read
            // whole before its size could be checked
            imports.MapPost("preview", async Task<Ok<ImportPreview>> (Guid accountId, HttpRequest request,
                    IImportsService service, CancellationToken cancellationToken) =>
                {
                    RefuseTooBig(request);
                    string fileName = ReadFileName(request);
                    ImportOptions? options = ReadOptions<ImportOptions>(request, ApiHeaders.ImportOptions);

                    return TypedResults.Ok(await service.PreviewImportAsync(accountId, fileName, request.Body,
                        options, cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            // The same file again, as the preview read it
            imports.MapPost("", async Task<Ok<ImportResult>> (Guid accountId, bool? includePossible,
                    HttpRequest request, IImportsService service, CancellationToken cancellationToken) =>
                {
                    RefuseTooBig(request);
                    string fileName = ReadFileName(request);
                    ImportOptions? options = ReadOptions<ImportOptions>(request, ApiHeaders.ImportOptions);

                    return TypedResults.Ok(await service.ImportAsync(accountId, fileName, request.Body, options,
                        includePossible ?? false, cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            // Another app's own export, which says itself which accounts it has
            imports.MapPost("app/preview", async Task<Ok<AppImportPreview>> (HttpRequest request,
                    IImportsService importsService, CancellationToken cancellationToken) =>
                {
                    RefuseTooBig(request);
                    string fileName = ReadFileName(request);
                    AppImportOptions? options = ReadOptions<AppImportOptions>(request, ApiHeaders.AppImportOptions);

                    return TypedResults.Ok(await importsService.PreviewAppImportAsync(fileName, request.Body, options,
                        cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            imports.MapPost("app", async Task<Ok<AppImportResult>> (HttpRequest request,
                    IImportsService importsService, CancellationToken cancellationToken) =>
                {
                    RefuseTooBig(request);
                    string fileName = ReadFileName(request);
                    AppImportOptions? options = ReadOptions<AppImportOptions>(request, ApiHeaders.AppImportOptions);

                    return TypedResults.Ok(await importsService.ImportFromAppAsync(fileName, request.Body,
                        options ?? new AppImportOptions(), cancellationToken));
                })
                .WithMetadata(new RequestSizeLimitAttribute(FileUploads.MaxRequestSize));

            imports.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IImportsService service,
                CancellationToken cancellationToken) =>
            {
                await service.UndoImportAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

#if DEBUG

            // The Debug page's test history, debug builds only
            imports.MapPost("test-history", async Task<NoContent> (IImportsService service,
                CancellationToken cancellationToken) =>
            {
                await service.CopyHistoryBackAsync(cancellationToken);
                return TypedResults.NoContent();
            });

#endif

            return api;
        }
    }

    /// <summary>
    /// Refuses a file before any of it's read when the request says it's too big.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <exception cref="DomainRuleException">It's too big.</exception>
    private static void RefuseTooBig(HttpRequest request)
    {
        if (request.ContentLength > FileUploads.MaxSize)
        {
            throw new DomainRuleException(FileUploads.TooBig);
        }
    }

    /// <summary>
    /// What the file is called, from <see cref="ApiHeaders.FileName"/>.
    /// </summary>
    /// <param name="request">The request.</param>
    private static string ReadFileName(HttpRequest request) =>
        Uri.UnescapeDataString(request.Headers[ApiHeaders.FileName].ToString());

    /// <summary>
    /// What the user chose for a file, from a header, null when it's left out.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="name">The header.</param>
    /// <typeparam name="T">What it holds.</typeparam>
    /// <exception cref="DomainRuleException">The header isn't options.</exception>
    private static T? ReadOptions<T>(HttpRequest request, string name) where T : class
    {
        string header = request.Headers[name].ToString();

        if (header.Length == 0)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(Uri.UnescapeDataString(header), ApiJson.Options);
        }
        catch (JsonException)
        {
            throw new DomainRuleException("How the file reads can't be understood.");
        }
    }
}
