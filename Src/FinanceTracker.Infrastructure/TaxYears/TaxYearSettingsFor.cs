using FinanceTracker.Domain.TaxYears;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.TaxYears;

/// <summary>
/// Finds a user's tax year settings to change, making them when they have none yet.
/// </summary>
internal static class TaxYearSettingsFor
{
    /// <summary>
    /// <paramref name="userId"/>'s settings, tracked, new ones added to <paramref name="context"/> when they have none.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<TaxYearSettings> UserAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        TaxYearSettings? settings = await context.TaxYearSettings.OwnedBy(userId)
            .SingleOrDefaultAsync(cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        settings = new TaxYearSettings(userId);
        context.TaxYearSettings.Add(settings);
        return settings;
    }
}
