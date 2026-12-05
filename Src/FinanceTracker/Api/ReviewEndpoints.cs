using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// The monthly review and year in review, see <see cref="IReviewService"/>.
/// </summary>
public static class ReviewEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// Maps the reviews under <see cref="ApiRoutes.Reviews"/>.
        /// </summary>
        public RouteGroupBuilder MapReviewEndpoints()
        {
            RouteGroupBuilder reviews = api.MapGroup(ApiRoutes.Reviews)
                .ReadableWithToken();

            reviews.MapGet("month/{year:int:range(2000,2100)}/{month:int:range(1,12)}",
                async Task<Ok<MonthlyReview>> (int year, int month, IReviewService reviewService,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await reviewService.GetMonthAsync(year, month, cancellationToken)));

            reviews.MapGet("year/{year:int:range(2000,2100)}",
                async Task<Ok<YearInReview>> (int year, bool? taxYear, IReviewService reviewService,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await reviewService.GetYearAsync(year, taxYear == true, cancellationToken)));

            return api;
        }
    }
}
