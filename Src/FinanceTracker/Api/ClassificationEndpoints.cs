using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the tag API.
/// </summary>
public static class ClassificationEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IClassificationService"/> at <see cref="ApiRoutes.Classifications"/>. Ids that don't exist or
        /// aren't the user's answer 404, a tag name the user already has answers 409.
        /// </summary>
        public RouteGroupBuilder MapClassificationEndpoints()
        {
            RouteGroupBuilder classifications = api.MapGroup(ApiRoutes.Classifications)
                .ReadableWithToken();

            classifications.MapGet(string.Empty, (IClassificationService service,
                    CancellationToken cancellationToken) =>
                service.GetAllCustomClassificationsAsync(cancellationToken));

            classifications.MapGet("{id:guid}", async Task<Ok<GetClassification>> (Guid id,
                    IClassificationService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetClassificationAsync(id, cancellationToken)));

            classifications.MapPost(string.Empty, async Task<Ok<Classification>> (AddClassifications request,
                        IClassificationService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddCustomClassificationAsync(request, cancellationToken)))
                .Validated<AddClassifications>()
                .ConflictWhenNameTaken();

            classifications.MapPut("{id:guid}", async Task<Ok<Classification>> (Guid id,
                        RenameClassification request, IClassificationService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.RenameCustomClassificationAsync(id, request, cancellationToken)))
                .Validated<RenameClassification>()
                .ConflictWhenNameTaken();

            classifications.MapPut("{id:guid}/group", async Task<Ok<Classification>> (Guid id,
                        ChangeTagGroup request, IClassificationService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeTagGroupAsync(id, request, cancellationToken)))
                .Validated<ChangeTagGroup>();

            classifications.MapGet("split", async Task<Ok<TagGroupSplit>> (IClassificationService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetTagGroupSplitAsync(cancellationToken)));

            classifications.MapPut("split", async Task<Ok<TagGroupSplit>> (TagGroupSplit request,
                        IClassificationService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeTagGroupSplitAsync(request, cancellationToken)))
                .Validated<TagGroupSplit>();

            classifications.MapPost("transactions", async Task<NoContent> (
                    AddCustomClassificationsToTransaction request, IClassificationService service,
                    CancellationToken cancellationToken) =>
                {
                    await service.AddCustomClassificationsToTransactionAsync(request, cancellationToken);
                    return TypedResults.NoContent();
                })
                .Validated<AddCustomClassificationsToTransaction>()
                .WritableWithToken();

            classifications.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IClassificationService service,
                CancellationToken cancellationToken) =>
            {
                await service.RemoveCustomClassificationAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
