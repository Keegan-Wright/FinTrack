using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the net worth API.
/// </summary>
public static class NetWorthEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="INetWorthService"/> at <see cref="ApiRoutes.NetWorth"/>, the histories taking an optional
        /// <c>from</c> day, and the projection.
        /// </summary>
        public RouteGroupBuilder MapNetWorthEndpoints()
        {
            RouteGroupBuilder netWorth = api.MapGroup(ApiRoutes.NetWorth)
                .ReadableWithToken();

            netWorth.MapGet(string.Empty, async Task<Ok<NetWorthHistory>> (DateOnly? from, INetWorthService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetNetWorthAsync(from, cancellationToken)));

            netWorth.MapGet("accounts", (DateOnly? from, INetWorthService service,
                    CancellationToken cancellationToken) =>
                service.GetBalanceHistoriesAsync(from, cancellationToken));

            // GET projection?extraMonthlySaving=200&yearsLater=2, a what if tried without saving it
            netWorth.MapGet("projection", async Task<Results<Ok<NetWorthProjection>, ProblemHttpResult>> (
                    INetWorthService service, CancellationToken cancellationToken, decimal extraMonthlySaving = 0,
                    int yearsLater = 0) =>
                {
                    ProjectionWhatIf whatIf = new()
                    {
                        ExtraMonthlySaving = extraMonthlySaving,
                        YearsLater = yearsLater
                    };

                    try
                    {
                        return TypedResults.Ok(await service.GetProjectionAsync(whatIf, cancellationToken));
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest,
                            title: "That what if is out of range.");
                    }
                });

            netWorth.MapPut("projection", async Task<Ok<NetWorthProjection>> (ProjectionSettings request,
                    INetWorthService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.SaveProjectionSettingsAsync(request, cancellationToken)))
                .Validated<ProjectionSettings>();

            return api;
        }
    }
}
