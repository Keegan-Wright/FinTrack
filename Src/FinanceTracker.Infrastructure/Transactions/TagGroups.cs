using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// The groups of the custom classifications that transactions in a view can carry, see <see cref="TagNames"/>.
/// </summary>
internal static class TagGroups
{
    /// <summary>
    /// The group of each tag in view that's in one, by id. A tag on someone else's transaction is in the group its
    /// owner chose.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, TagGroup>> LoadAsync(FinanceTrackerContext context,
        AccountsInView view, CancellationToken cancellationToken)
    {
        IQueryable<Guid> shared = context.SharedWith(view.UserId, ShareItemType.Classification);

        // The group is encrypted, so tags in none are left out after it's read
        List<CustomClassification> tags = await context.CustomClassifications
            .OwnedByAnyOrShared([view.UserId, .. view.SharedOwnerIds], shared)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, TagGroup> groups = [];

        foreach (CustomClassification tag in tags)
        {
            if (tag.Group is { } group)
            {
                groups[tag.Id] = group;
            }
        }

        return groups;
    }
}
