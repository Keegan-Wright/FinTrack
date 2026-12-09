using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the settle up API.
/// </summary>
public static class SettleUpEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="ISettleUpService"/> at <see cref="ApiRoutes.SettleUp"/>.
        /// </summary>
        public RouteGroupBuilder MapSettleUpEndpoints()
        {
            RouteGroupBuilder settleUp = api.MapGroup(ApiRoutes.SettleUp)
                .ReadableWithToken();

            settleUp.MapGet(string.Empty, (ISettleUpService service, CancellationToken cancellationToken) =>
                service.GetPeopleAsync(cancellationToken));

            settleUp.MapPost("{householdMemberId:guid}/settlements", async Task<Ok<SettleUpPerson>> (
                        Guid householdMemberId, RecordSettlement request, ISettleUpService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.SettleAsync(householdMemberId, request, cancellationToken)))
                .Validated<RecordSettlement>();

            settleUp.MapDelete("settlements/{settlementId:guid}", async Task<NoContent> (Guid settlementId,
                ISettleUpService service, CancellationToken cancellationToken) =>
            {
                await service.RemoveSettlementAsync(settlementId, cancellationToken);
                return TypedResults.NoContent();
            });

            settleUp.MapPost("payments/{transactionId:guid}/dismiss", async Task<NoContent> (Guid transactionId,
                ISettleUpService service, CancellationToken cancellationToken) =>
            {
                await service.DismissPaymentAsync(transactionId, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
