using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace FinanceTracker.Client.Common.Extensions;

/// <summary>
/// MudBlazor's services as FinTrack sets them up, the same on the server and in the browser.
/// </summary>
public static class MudServicesExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds MudBlazor's services. Snackbars show at the bottom right, clear of the app bar's buttons and the
        /// actions at the top of each page.
        /// </summary>
        /// <returns>The services, for chaining.</returns>
        public IServiceCollection AddFinTrackMudServices() =>
            services.AddMudServices(static config =>
                config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight);
    }
}
