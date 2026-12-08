using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the places API.
/// </summary>
public static class PlaceEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IPlacesService"/> at <see cref="ApiRoutes.Places"/>. The Places report is with the others, at
        /// <see cref="ApiRoutes.Reports"/>.
        /// </summary>
        public RouteGroupBuilder MapPlaceEndpoints()
        {
            RouteGroupBuilder places = api.MapGroup(ApiRoutes.Places)
                .ReadableWithToken();

            places.MapGet(string.Empty, async Task<Ok<KnownPlaces>> (IPlacesService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetKnownPlacesAsync(cancellationToken)));

            places.MapGet("renamed", (IPlacesService service, CancellationToken cancellationToken) =>
                service.GetRenamedPlacesAsync(cancellationToken));

            places.MapPut("name", async Task<NoContent> (RenamePlace request, IPlacesService service,
                    CancellationToken cancellationToken) =>
                {
                    await service.RenamePlaceAsync(request, cancellationToken);
                    return TypedResults.NoContent();
                })
                .Validated<RenamePlace>();

            places.MapPost("reset", async Task<NoContent> (ResetPlace request, IPlacesService service,
                    CancellationToken cancellationToken) =>
                {
                    await service.ResetPlaceAsync(request, cancellationToken);
                    return TypedResults.NoContent();
                })
                .Validated<ResetPlace>();

            return api;
        }
    }
}
