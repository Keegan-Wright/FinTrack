using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Finds a user's net worth projection settings.
/// </summary>
internal static class ProjectionSettingsFor
{
    /// <summary>
    /// The user's settings, or new ones as they start when they've never changed them. New ones are only saved when
    /// <paramref name="addNew"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="addNew">Whether new ones are added to the context, to be saved.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<ProjectionSettings> UserAsync(FinanceTrackerContext context, Guid userId, bool addNew,
        CancellationToken cancellationToken)
    {
        ProjectionSettings? settings = await context.ProjectionSettings.OwnedBy(userId)
            .SingleOrDefaultAsync(cancellationToken);

        if (settings is not null)
        {
            return settings;
        }

        settings = new ProjectionSettings(userId);

        if (addNew)
        {
            context.ProjectionSettings.Add(settings);
        }

        return settings;
    }
}
