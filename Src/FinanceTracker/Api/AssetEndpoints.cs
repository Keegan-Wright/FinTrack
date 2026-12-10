using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the asset API.
/// </summary>
public static class AssetEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IAssetsService"/> at <see cref="ApiRoutes.Assets"/>. Ids the user can't see, or can't change
        /// when changing one, and days an asset has no value for, answer 404. A value for a day after today, or taking
        /// away an asset's only value, answers 422.
        /// </summary>
        public RouteGroupBuilder MapAssetEndpoints()
        {
            RouteGroupBuilder assets = api.MapGroup(ApiRoutes.Assets)
                .ReadableWithToken();

            assets.MapGet(string.Empty, (IAssetsService service, CancellationToken cancellationToken) =>
                service.GetAssetsAsync(cancellationToken));

            assets.MapGet("{id:guid}", async Task<Ok<Asset>> (Guid id, IAssetsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAssetAsync(id, cancellationToken)));

            assets.MapPost(string.Empty, async Task<Ok<Asset>> (NewAsset request, IAssetsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddAssetAsync(request, cancellationToken)))
                .Validated<NewAsset>()
                .ConflictWhenNameTaken();

            assets.MapPut("{id:guid}", async Task<Ok<Asset>> (Guid id, SaveAsset request, IAssetsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateAssetAsync(id, request, cancellationToken)))
                .Validated<SaveAsset>()
                .ConflictWhenNameTaken();

            assets.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IAssetsService service,
                CancellationToken cancellationToken) =>
            {
                await service.DeleteAssetAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            assets.MapPut("{id:guid}/values", async Task<Ok<Asset>> (Guid id, SetAssetValue request,
                        IAssetsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SetValueAsync(id, request, cancellationToken)))
                .Validated<SetAssetValue>();

            assets.MapDelete("{id:guid}/values/{on}", async Task<Ok<Asset>> (Guid id, DateOnly on,
                    IAssetsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.RemoveValueAsync(id, on, cancellationToken)));

            assets.MapPut("payments/{transactionId:guid}", async Task<Ok<Transaction>> (Guid transactionId,
                    PayIntoAsset request, IAssetsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.PayIntoAssetAsync(transactionId, request, cancellationToken)));

            return api;
        }
    }
}
