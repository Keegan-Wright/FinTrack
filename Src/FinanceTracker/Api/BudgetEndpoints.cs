using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the budget API.
/// </summary>
public static class BudgetEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IBudgetsService"/> at <see cref="ApiRoutes.Budgets"/>. Ids that don't exist or aren't the user's,
        /// and tags that aren't theirs, answer 404. Making a savings goal with a name that's taken answers 409.
        /// </summary>
        public RouteGroupBuilder MapBudgetEndpoints()
        {
            RouteGroupBuilder budgets = api.MapGroup(ApiRoutes.Budgets)
                .ReadableWithToken();

            budgets.MapGet("month/{year:int:range(1,9998)}/{month:int:range(1,12)}",
                async Task<Ok<BudgetMonthOverview>> (int year, int month, bool? ignoreView,
                        IBudgetsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.GetMonthAsync(year, month, ignoreView ?? false,
                        cancellationToken)));

            budgets.MapGet(string.Empty, (IBudgetsService service, CancellationToken cancellationToken) =>
                service.GetBudgetsAsync(cancellationToken));

            budgets.MapGet("one-off", (IBudgetsService service, CancellationToken cancellationToken) =>
                service.GetOneOffBudgetsAsync(cancellationToken));

            budgets.MapGet("one-off/status", async Task<Ok<List<OneOffBudgetStatus>>> (bool? ignoreView,
                    IBudgetsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetOneOffStatusesAsync(ignoreView ?? false, cancellationToken)));

            budgets.MapGet("accounts", (IBudgetsService service, CancellationToken cancellationToken) =>
                service.GetAccountsAsync(cancellationToken));

            budgets.MapGet("{id:guid}", async Task<Ok<Budget>> (Guid id, IBudgetsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetBudgetAsync(id, cancellationToken)));

            budgets.MapPost(string.Empty, async Task<Ok<Budget>> (SaveBudget request, IBudgetsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddBudgetAsync(request, cancellationToken)))
                .Validated<SaveBudget>()
                .ConflictWhenNameTaken();

            budgets.MapPut("{id:guid}", async Task<Ok<Budget>> (Guid id, SaveBudget request, IBudgetsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateBudgetAsync(id, request, cancellationToken)))
                .Validated<SaveBudget>()
                .ConflictWhenNameTaken();

            budgets.MapGet("moves", (IBudgetsService budgetsService, CancellationToken cancellationToken) =>
                budgetsService.GetMovesAsync(cancellationToken));

            budgets.MapPost("moves", async Task<Ok<BudgetMove>> (MoveBudgetMoney request,
                        IBudgetsService budgetsService, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await budgetsService.MoveMoneyAsync(request, cancellationToken)))
                .Validated<MoveBudgetMoney>();

            budgets.MapDelete("moves/{id:guid}", async Task<NoContent> (Guid id, IBudgetsService budgetsService,
                CancellationToken cancellationToken) =>
            {
                await budgetsService.UndoMoveAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

            budgets.MapDelete("{id:guid}", async Task<NoContent> (Guid id, IBudgetsService service,
                CancellationToken cancellationToken) =>
            {
                await service.DeleteBudgetAsync(id, cancellationToken);
                return TypedResults.NoContent();
            });

#if DEBUG

            // The Debug page's test carry-over budget
            budgets.MapPost("test-carry-over", async Task<Ok<Budget>> (IBudgetsService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.AddTestCarryOverBudgetAsync(cancellationToken)));

#endif

            return api;
        }
    }
}
