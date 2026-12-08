using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the money owed API.
/// </summary>
public static class MoneyOwedEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IMoneyOwedService"/> at <see cref="ApiRoutes.MoneyOwed"/>.
        /// </summary>
        public RouteGroupBuilder MapMoneyOwedEndpoints()
        {
            RouteGroupBuilder owed = api.MapGroup(ApiRoutes.MoneyOwed)
                .ReadableWithToken();

            owed.MapGet(string.Empty, (IMoneyOwedService service, CancellationToken cancellationToken) =>
                service.GetOwedAsync(cancellationToken));

            owed.MapPost(string.Empty, async Task<Ok<OwedMoney>> (ExpectMoneyBack request,
                        IMoneyOwedService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ExpectAsync(request, cancellationToken)))
                .Validated<ExpectMoneyBack>();

            owed.MapGet("{id:guid}/money-in", (Guid id, IMoneyOwedService service,
                CancellationToken cancellationToken) => service.GetMoneyInAsync(id, cancellationToken));

            owed.MapPost("{id:guid}/tick-off", async Task<NoContent> (Guid id, TickOffMoneyBack request,
                IMoneyOwedService service, CancellationToken cancellationToken) =>
            {
                await service.TickOffAsync(id, request, cancellationToken);
                return TypedResults.NoContent();
            });

            owed.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IMoneyOwedService service,
                CancellationToken cancellationToken) =>
            {
                await service.RemoveAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
