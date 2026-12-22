using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// The things of one kind a user sees that are only ever shared by choice. Their own, and those another person chose
/// to share with them, such as budgets and calendar events.
/// </summary>
internal static class SharedChosenItems
{
    /// <summary>
    /// Every one of <paramref name="items"/> <paramref name="userId"/> sees, untracked, their own first.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="items">All of the kind, such as <c>context.Budgets</c>.</param>
    /// <param name="userId">The user.</param>
    /// <param name="itemType">Which kind they are, as shares name it.</param>
    /// <param name="justMe">Their Just me view. It leaves out what belongs to someone else in the household, and
    /// what's shared with them unless it belongs to them, see <see cref="HouseholdBelonging"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<VisibleItem<T>>> ForAsync<T>(FinanceTrackerContext context, IQueryable<T> items,
        Guid userId, ShareItemType itemType, bool justMe, CancellationToken cancellationToken)
        where T : AggregateRoot
    {
        ArgumentNullException.ThrowIfNull(context);
        List<T> own = await items.Where(x => x.UserId == userId).AsNoTracking().ToListAsync(cancellationToken);

        var chosen = await (
                from share in context.ChosenSharesWith(userId, itemType)
                join item in items on share.ItemId equals item.Id
                where item.UserId == share.UserId
                select new { Item = item, share.Mode })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Guid> ownerIds = chosen.Select(static x => x.Item.UserId).Distinct().ToList();
        Dictionary<Guid, string> names = await OwnerNamesAsync(context, ownerIds, cancellationToken);

        if (justMe)
        {
            IReadOnlySet<Guid> you = await HouseholdBelonging.YouAsMembersAsync(context, userId, cancellationToken);
            own = own.Where(x => HouseholdBelonging.KeepsInJustMe(x, you, isOwn: true)).ToList();
            chosen = chosen.Where(x => HouseholdBelonging.KeepsInJustMe(x.Item, you, isOwn: false)).ToList();
        }

        return
        [
            .. own.Select(static x => new VisibleItem<T>(x, null, true)),
            .. chosen.Select(x => new VisibleItem<T>(x.Item, names.GetValueOrDefault(x.Item.UserId, string.Empty),
                x.Mode == ShareMode.AllowChanges))
        ];
    }

    /// <summary>
    /// <paramref name="chosen"/> with <paramref name="following"/>, other people's that go with an account shared with
    /// the user, shared the same way as it. One that's both chosen and following an account can be changed when either
    /// allows it. Their own first.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="chosen">What <see cref="ForAsync{T}"/> found.</param>
    /// <param name="following">Other people's on the accounts in <paramref name="view"/> shared with the user.</param>
    /// <param name="accountOf">The account each of <paramref name="following"/> goes with.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<VisibleItem<T>>> WithFollowingAsync<T>(FinanceTrackerContext context,
        List<VisibleItem<T>> chosen, List<T> following, Func<T, Guid> accountOf, AccountsInView view,
        CancellationToken cancellationToken)
        where T : AggregateRoot
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(following);
        ArgumentNullException.ThrowIfNull(accountOf);
        ArgumentNullException.ThrowIfNull(view);

        if (view.IsJustMe)
        {
            following = following
                .Where(x => HouseholdBelonging.KeepsInJustMe(x, view.YouAsMembers, isOwn: false)).ToList();
        }

        Dictionary<Guid, VisibleItem<T>> byId = chosen.ToDictionary(static x => x.Item.Id);
        List<Guid> ownerIds = following.Select(static x => x.UserId).Distinct().ToList();
        Dictionary<Guid, string> names = await OwnerNamesAsync(context, ownerIds, cancellationToken);

        foreach (T item in following)
        {
            bool canChange = view.ChangeableAccountIds.Contains(accountOf(item));

            if (byId.TryGetValue(item.Id, out VisibleItem<T>? already))
            {
                canChange |= already.CanChange;
            }

            byId[item.Id] = new VisibleItem<T>(item, names.GetValueOrDefault(item.UserId, string.Empty), canChange);
        }

        return [.. byId.Values.OrderBy(static x => !x.IsOwn)];
    }

    /// <summary>
    /// The first and last names of <paramref name="ownerIds"/>, by user.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerIds">The owners.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, string>> OwnerNamesAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> ownerIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        return await context.Users.AsNoTracking()
            .Where(x => ownerIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => $"{x.FirstName} {x.LastName}".Trim(), cancellationToken);
    }

    /// <summary>
    /// Whether <paramref name="userId"/> chose to share their <paramref name="itemId"/> with anyone they're linked
    /// with.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="itemType">What kind of thing it is.</param>
    /// <param name="itemId">The item's id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<bool> IsSharedAsync(FinanceTrackerContext context, Guid userId, ShareItemType itemType,
        Guid itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        return (
                from share in context.Shares
                join link in context.UserLinks on share.LinkId equals link.Id
                where share.UserId == userId && share.ItemType == itemType && share.ItemId == itemId &&
                      share.Reason == ShareReason.Chosen && link.Status == UserLinkStatus.Accepted
                select share.Id)
            .AnyAsync(cancellationToken);
    }
}
