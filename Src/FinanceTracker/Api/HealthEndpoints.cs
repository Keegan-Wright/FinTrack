using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the health figures API.
/// </summary>
public static class HealthEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IHealthService"/> at <see cref="ApiRoutes.Health"/>.
        /// </summary>
        public RouteGroupBuilder MapHealthEndpoints()
        {
            RouteGroupBuilder health = api.MapGroup(ApiRoutes.Health)
                .ReadableWithToken();

            health.MapGet(string.Empty, async Task<Ok<HealthFigures>> (IHealthService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetHealthAsync(cancellationToken)));

            return api;
        }
    }
}
