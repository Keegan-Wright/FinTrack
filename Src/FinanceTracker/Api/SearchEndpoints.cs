using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the search API.
/// </summary>
public static class SearchEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="ISearchService"/> at <see cref="ApiRoutes.Search"/>. The names search finds are at
        /// <c>names</c>, and the recent searches at <c>recent</c>. Only for the app itself, not API tokens.
        /// </summary>
        public RouteGroupBuilder MapSearchEndpoints()
        {
            RouteGroupBuilder search = api.MapGroup(ApiRoutes.Search);

            search.MapGet("names", (ISearchService service, CancellationToken cancellationToken) =>
                service.GetNamesAsync(cancellationToken));

            search.MapGet("recent", (ISearchService service, CancellationToken cancellationToken) =>
                service.GetRecentSearchesAsync(cancellationToken));

            search.MapPost("recent", (RememberSearch request, ISearchService service,
                        CancellationToken cancellationToken) =>
                    service.RememberSearchAsync(request, cancellationToken))
                .Validated<RememberSearch>();

            search.MapDelete("recent", async (ISearchService service, CancellationToken cancellationToken) =>
            {
                await service.ClearRecentSearchesAsync(cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
