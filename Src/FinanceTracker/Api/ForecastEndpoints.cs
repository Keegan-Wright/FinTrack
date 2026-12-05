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
        /// <see cref="IForecastService"/> at <see cref="ApiRoutes.Forecast"/>, and
        /// <see cref="IForecastScenariosService"/> at <see cref="ApiRoutes.ForecastScenarios"/>. Changing what to keep
        /// at least with an amount below nothing, or a what if a change of which lacks what its kind needs, answers
        /// 400. A saved what if's id that doesn't exist or isn't the user's answers 404.
        /// </summary>
        public RouteGroupBuilder MapForecastEndpoints()
        {
            RouteGroupBuilder forecast = api.MapGroup(ApiRoutes.Forecast)
                .ReadableWithToken();

            forecast.MapGet(string.Empty, async Task<Ok<CashFlowForecast>> (IForecastService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetForecastAsync(cancellationToken)));

            forecast.MapPut("keep-at-least", async Task<Ok<CashFlowForecast>> (ChangeKeepAtLeast request,
                        IForecastService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeKeepAtLeastAsync(request, cancellationToken)))
                .Validated<ChangeKeepAtLeast>();

            forecast.MapPost("what-if", async Task<Ok<WhatIfResult>> (TryWhatIf request, IForecastService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.WhatIfAsync(request, cancellationToken)))
                .Validated<TryWhatIf>();

            RouteGroupBuilder scenarios = api.MapGroup(ApiRoutes.ForecastScenarios)
                .ReadableWithToken();

            scenarios.MapGet(string.Empty, (IForecastScenariosService service, CancellationToken cancellationToken) =>
                service.GetScenariosAsync(cancellationToken));

            scenarios.MapPost(string.Empty, async Task<Ok<ForecastScenario>> (SaveForecastScenario request,
                        IForecastScenariosService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddScenarioAsync(request, cancellationToken)))
                .Validated<SaveForecastScenario>();

            scenarios.MapPut("{id:guid}", async Task<Ok<ForecastScenario>> (Guid id, SaveForecastScenario request,
                        IForecastScenariosService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateScenarioAsync(id, request, cancellationToken)))
                .Validated<SaveForecastScenario>();

            scenarios.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IForecastScenariosService service,
                CancellationToken cancellationToken) =>
            {
                await service.DeleteScenarioAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
