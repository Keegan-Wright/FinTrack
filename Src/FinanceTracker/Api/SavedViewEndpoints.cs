using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the saved views API.
/// </summary>
public static class SavedViewEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="ISavedViewsService"/> at <see cref="ApiRoutes.SavedViews"/>. Views the user can't see, or can't
        /// change when changing, answer 404, and a name they already use 409.
        /// </summary>
        public RouteGroupBuilder MapSavedViewEndpoints()
        {
            RouteGroupBuilder views = api.MapGroup(ApiRoutes.SavedViews)
                .ReadableWithToken();

            views.MapGet(string.Empty, (ISavedViewsService service, CancellationToken cancellationToken) =>
                service.GetSavedViewsAsync(cancellationToken));

            views.MapPost(string.Empty, async Task<Ok<SavedView>> (SaveSavedView request,
                        ISavedViewsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddSavedViewAsync(request, cancellationToken)))
                .Validated<SaveSavedView>()
                .ConflictWhenNameTaken();

            views.MapPut("{id:guid}", async Task<Ok<SavedView>> (Guid id, SaveSavedView request,
                        ISavedViewsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateSavedViewAsync(id, request, cancellationToken)))
                .Validated<SaveSavedView>()
                .ConflictWhenNameTaken();

            views.MapDelete("{id:guid}", (Guid id, ISavedViewsService service,
                    CancellationToken cancellationToken) => service.DeleteSavedViewAsync(id, cancellationToken))
                .NotFoundWhenNone();

            views.MapPut("{id:guid}/pin", async Task<Ok<SavedView>> (Guid id, ISavedViewsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.PinSavedViewAsync(id, pinned: true, cancellationToken)));

            views.MapDelete("{id:guid}/pin", async Task<Ok<SavedView>> (Guid id, ISavedViewsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.PinSavedViewAsync(id, pinned: false, cancellationToken)));

            return api;
        }
    }
}
