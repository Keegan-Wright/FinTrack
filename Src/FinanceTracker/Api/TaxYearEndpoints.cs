using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the tax year API.
/// </summary>
public static class TaxYearEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="ITaxYearService"/> at <see cref="ApiRoutes.TaxYear"/>. A tax year that hasn't started answers
        /// 404, as does an asset that isn't theirs, and amounts below 0 answer 400. An asset that isn't an ISA
        /// answers 422.
        /// </summary>
        public RouteGroupBuilder MapTaxYearEndpoints()
        {
            RouteGroupBuilder taxYear = api.MapGroup(ApiRoutes.TaxYear)
                .ReadableWithToken();

            // GET ?startYear=2025 for 6 April 2025 to 5 April 2026, none for the current tax year
            taxYear.MapGet(string.Empty, async Task<Results<Ok<TaxYearSummary>, ProblemHttpResult>> (
                ITaxYearService service, CancellationToken cancellationToken, int? startYear = null) =>
            {
                try
                {
                    return TypedResults.Ok(await service.GetTaxYearAsync(startYear, cancellationToken));
                }
                catch (ArgumentOutOfRangeException)
                {
                    return NoSuchYear();
                }
            });

            taxYear.MapPut("allowances", async Task<Results<Ok<TaxYearSummary>, ProblemHttpResult>> (
                    ChangeTaxYearAllowances request, ITaxYearService service, CancellationToken cancellationToken,
                    int? startYear = null) =>
                {
                    try
                    {
                        return TypedResults.Ok(await service.ChangeAllowancesAsync(request, startYear,
                            cancellationToken));
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return NoSuchYear();
                    }
                })
                .Validated<ChangeTaxYearAllowances>();

            // PUT isa-assets/{assetId}?startYear=2025, what was paid into one of their ISA assets from elsewhere
            taxYear.MapPut("isa-assets/{assetId:guid}", async Task<Results<Ok<TaxYearSummary>, ProblemHttpResult>> (
                    Guid assetId, ChangeIsaPaidElsewhere request, ITaxYearService service,
                    CancellationToken cancellationToken, int? startYear = null) =>
                {
                    try
                    {
                        return TypedResults.Ok(await service.ChangeIsaPaidElsewhereAsync(assetId, request, startYear,
                            cancellationToken));
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return NoSuchYear();
                    }
                })
                .Validated<ChangeIsaPaidElsewhere>();

            return api;
        }
    }

    /// <summary>
    /// The answer for a tax year that hasn't started.
    /// </summary>
    private static ProblemHttpResult NoSuchYear() =>
        TypedResults.Problem("That tax year hasn't started.", statusCode: StatusCodes.Status404NotFound);
}
