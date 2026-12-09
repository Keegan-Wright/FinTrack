using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the account API.
/// </summary>
public static class AccountEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IAccountService"/> at <see cref="ApiRoutes.Accounts"/>.
        /// </summary>
        public RouteGroupBuilder MapAccountEndpoints()
        {
            RouteGroupBuilder accounts = api.MapGroup(ApiRoutes.Accounts)
                .ReadableWithToken();

            // GET ?transactions=5, each account with its 5 newest transactions
            accounts.MapGet(string.Empty, (int transactions, IAccountService service,
                    CancellationToken cancellationToken) =>
                service.GetAccountsAndMostRecentTransactionsAsync(transactions, cancellationToken));

            accounts.MapPut("{id:guid}/savings", async Task<NoContent> (Guid id, ChangeAccountSavings request,
                IAccountService service, CancellationToken cancellationToken) =>
            {
                await service.ChangeSavingsAsync(id, request, cancellationToken);
                return TypedResults.NoContent();
            });

            // A card can't be an ISA, which answers 422
            accounts.MapPut("{id:guid}/isa", async Task<NoContent> (Guid id, ChangeAccountIsa request,
                IAccountService service, CancellationToken cancellationToken) =>
            {
                await service.ChangeIsaAsync(id, request, cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
