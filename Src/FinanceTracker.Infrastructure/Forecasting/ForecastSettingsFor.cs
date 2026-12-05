using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <summary>
/// Finds a user's forecast settings to change, making them when they have none yet.
/// </summary>
internal static class ForecastSettingsFor
{
    /// <summary>
    /// <paramref name="userId"/>'s settings, tracked, new ones added to <paramref name="context"/> when they have none.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<ForecastSettings> UserAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        ForecastSettings? settings = await context.ForecastSettings.OwnedBy(userId)
            .SingleOrDefaultAsync(cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        settings = new ForecastSettings(userId);
        context.ForecastSettings.Add(settings);
        return settings;
    }
}
