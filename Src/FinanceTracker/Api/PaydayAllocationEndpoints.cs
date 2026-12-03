using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the payday allocation API.
/// </summary>
public static class PaydayAllocationEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IPaydayAllocationService"/> at <see cref="ApiRoutes.PaydayAllocation"/>. Saving with an account,
        /// budget, goal or debt the user doesn't see answers 404, deleting when there's none answers 404.
        /// </summary>
        public RouteGroupBuilder MapPaydayAllocationEndpoints()
        {
            RouteGroupBuilder allocation = api.MapGroup(ApiRoutes.PaydayAllocation)
                .ReadableWithToken();

            allocation.MapGet(string.Empty, async Task<Ok<YourPaydayAllocation>> (IPaydayAllocationService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllocationAsync(cancellationToken)));

            allocation.MapGet("choices", async Task<Ok<PaydayAllocationChoices>> (IPaydayAllocationService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetChoicesAsync(cancellationToken)));

            allocation.MapPut(string.Empty, async Task<Ok<YourPaydayAllocation>> (SavePaydayAllocation request,
                        IPaydayAllocationService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SaveAllocationAsync(request, cancellationToken)))
                .Validated<SavePaydayAllocation>();

            allocation.MapDelete(string.Empty, (IPaydayAllocationService service,
                    CancellationToken cancellationToken) =>
                service.DeleteAllocationAsync(cancellationToken))
                .NotFoundWhenNone();

            return api;
        }
    }
}
