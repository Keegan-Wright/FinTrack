using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the cash flow forecast API.
/// </summary>
public static class ForecastEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IForecastService"/> at <see cref="ApiRoutes.Forecast"/>.
        /// </summary>
        public RouteGroupBuilder MapForecastEndpoints()
        {
            RouteGroupBuilder forecast = api.MapGroup(ApiRoutes.Forecast)
                .ReadableWithToken();

            forecast.MapGet(string.Empty, async Task<Ok<CashFlowForecast>> (IForecastService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetForecastAsync(cancellationToken)));

            return api;
        }
    }
}
