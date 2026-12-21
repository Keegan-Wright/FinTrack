using FinanceTracker.Contracts;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;

namespace FinanceTracker.Infrastructure.Renewals;

/// <summary>
/// The renewals a user sees. Their own, and those another person chose to share with them, see
/// <see cref="ShareItemType.Renewal"/>.
/// </summary>
internal static class SharedRenewals
{
    /// <summary>
    /// Every renewal <paramref name="userId"/> sees, untracked, their own first.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="justMe">Their Just me view, which leaves out those belonging to someone else.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<List<VisibleItem<Renewal>>> ForAsync(FinanceTrackerContext context, Guid userId,
        bool justMe, CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.Renewals, userId, ShareItemType.Renewal, justMe,
            cancellationToken);

    /// <summary>
    /// Renewal <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">They can't see it, or can't change it.</exception>
    public static async Task<VisibleItem<Renewal>> VisibleAsync(FinanceTrackerContext context, Guid userId, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        List<VisibleItem<Renewal>> renewals = await ForAsync(context, userId, justMe: false, cancellationToken);
        VisibleItem<Renewal>? found = renewals.SingleOrDefault(x => x.Item.Id == id);

        if (found is null || (mustChange && !found.CanChange))
        {
            throw new NotFoundException($"No renewal {id} the user can see or change was found.");
        }

        return found;
    }
}
