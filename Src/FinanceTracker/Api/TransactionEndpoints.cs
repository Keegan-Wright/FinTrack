using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the transaction API.
/// </summary>
public static class TransactionEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="ITransactionsService"/> at <see cref="ApiRoutes.Transactions"/>. Transactions that don't exist or
        /// aren't the user's, and bank classifications they don't have, answer 404. A split that can't be made answers
        /// 409 with the reason.
        /// </summary>
        public RouteGroupBuilder MapTransactionEndpoints()
        {
            RouteGroupBuilder transactions = api.MapGroup(ApiRoutes.Transactions)
                .ReadableWithToken();

            // POST, the filters are the same body the reports take
            transactions.MapPost("search", (FilterTransactions request, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                service.GetAllTransactionsAsync(request, cancellationToken))
                .ReadsOnly();

            // A page at a time, for a list too long to send whole
            transactions.MapPost("page", async Task<Ok<TransactionPage>> (TransactionPageRequest request,
                    ITransactionsService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.GetTransactionPageAsync(request, cancellationToken)))
                .Validated<TransactionPageRequest>()
                .ReadsOnly();

            // One change to many, chosen or by filter. Not for a token, which changes one at a time. 404 for a tag, bill or debt
            // they can't use, 422 when the filter matches too many
            transactions.MapPost("changes", async Task<Ok<ChangedTransactions>> (ChangeTransactions request,
                        IBulkChangesService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeAsync(request, cancellationToken)))
                .Validated<ChangeTransactions>();

            transactions.MapPost("{id:guid}/bank-classifications/hide", async Task<Ok<Transaction>> (Guid id,
                        ChangeBankClassification request, ITransactionsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.HideBankClassificationAsync(id, request, cancellationToken)))
                .Validated<ChangeBankClassification>();

            transactions.MapPost("{id:guid}/bank-classifications/show", async Task<Ok<Transaction>> (Guid id,
                        ChangeBankClassification request, ITransactionsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ShowBankClassificationAsync(id, request, cancellationToken)))
                .Validated<ChangeBankClassification>();

            // 409 with the reason when the transaction can't be split that way, e.g. it's pending
            transactions.MapPut("{id:guid}/splits", async Task<Results<Ok<Transaction>, ProblemHttpResult>> (Guid id,
                    SplitTransaction request, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        return TypedResults.Ok(await service.SplitAsync(id, request, cancellationToken));
                    }
                    catch (CannotSplitTransactionException ex)
                    {
                        return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
                    }
                })
                .Validated<SplitTransaction>();

            transactions.MapDelete("{id:guid}/splits", async Task<Ok<Transaction>> (Guid id,
                    ITransactionsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.UnsplitAsync(id, cancellationToken)));

            // Null makes it the household's as a whole
            transactions.MapPut("{id:guid}/belongs-to", async Task<Ok<Transaction>> (Guid id,
                    ChangeTransactionBelonging request, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeBelongingAsync(id, request, cancellationToken)));

            // A blank note clears it
            transactions.MapPut("{id:guid}/note", async Task<Ok<Transaction>> (Guid id,
                        ChangeTransactionNote request, ITransactionsService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.ChangeNoteAsync(id, request, cancellationToken)))
                .Validated<ChangeTransactionNote>()
                .WritableWithToken();

            // Money out said to be interest answers 422
            transactions.MapPut("{id:guid}/interest", async Task<Ok<Transaction>> (Guid id,
                    ChangeTransactionInterest request, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeInterestAsync(id, request, cancellationToken)));

            transactions.MapPut("{id:guid}/purchase-dates", async Task<Ok<Transaction>> (Guid id,
                    ChangePurchaseDates request, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangePurchaseDatesAsync(id, request, cancellationToken)));

            transactions.MapGet("{id:guid}", async Task<Ok<Transaction>> (Guid id, ITransactionsService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetTransactionAsync(id, cancellationToken)));

            RouteGroupBuilder filters = transactions.MapGroup("filters");

            filters.MapGet("accounts", (ITransactionsService service, CancellationToken cancellationToken) =>
                service.GetAccountsForTransactionFiltersAsync(cancellationToken));

            filters.MapGet("providers", (ITransactionsService service, CancellationToken cancellationToken) =>
                service.GetProvidersForTransactionFiltersAsync(cancellationToken));

            filters.MapGet("types", (ITransactionsService service, CancellationToken cancellationToken) =>
                service.GetTypesForTransactionFiltersAsync(cancellationToken));

            filters.MapGet("categories", (ITransactionsService service, CancellationToken cancellationToken) =>
                service.GetCategoriesForTransactionFiltersAsync(cancellationToken));

            filters.MapGet("tags", (ITransactionsService service, CancellationToken cancellationToken) =>
                service.GetTagsForTransactionFiltersAsync(cancellationToken));

            return api;
        }
    }
}
