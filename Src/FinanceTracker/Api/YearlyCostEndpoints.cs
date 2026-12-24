using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the yearly costs API.
/// </summary>
public static class YearlyCostEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IYearlyCostsService"/> at <see cref="ApiRoutes.YearlyCosts"/>. Asking for an existing goal and a
        /// new one at once answers 400. A bill or goal that doesn't exist or isn't the user's answers 404.
        /// </summary>
        public RouteGroupBuilder MapYearlyCostEndpoints()
        {
            RouteGroupBuilder yearlyCosts = api.MapGroup(ApiRoutes.YearlyCosts)
                .ReadableWithToken();

            yearlyCosts.MapGet(string.Empty, async Task<Ok<YearlyCosts>> (bool? ignoreView,
                    IYearlyCostsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetYearlyCostsAsync(ignoreView ?? false, cancellationToken)));

            yearlyCosts.MapPut("bills/{id:guid}/goal", async Task<Ok<YearlyCosts>> (Guid id,
                        SaveYearlyCostGoal request, IYearlyCostsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SetBillGoalAsync(id, request, cancellationToken)))
                .Validated<SaveYearlyCostGoal>();

            return api;
        }
    }
}
