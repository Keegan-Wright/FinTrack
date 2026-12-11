using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the dashboard layout API.
/// </summary>
public static class DashboardLayoutEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IDashboardLayoutService"/> at <see cref="ApiRoutes.DashboardLayout"/>. Only for the app itself,
        /// not API tokens.
        /// </summary>
        public RouteGroupBuilder MapDashboardLayoutEndpoints()
        {
            RouteGroupBuilder layout = api.MapGroup(ApiRoutes.DashboardLayout);

            layout.MapGet(string.Empty, (IDashboardLayoutService service, CancellationToken cancellationToken) =>
                service.GetLayoutAsync(cancellationToken));

            layout.MapPut(string.Empty, (DashboardCards request, IDashboardLayoutService service,
                        CancellationToken cancellationToken) =>
                    service.SaveLayoutAsync(request, cancellationToken))
                .Validated<DashboardCards>();

            layout.MapDelete(string.Empty, async (IDashboardLayoutService service,
                CancellationToken cancellationToken) =>
            {
                await service.ResetLayoutAsync(cancellationToken);
                return TypedResults.NoContent();
            });

            return api;
        }
    }
}
