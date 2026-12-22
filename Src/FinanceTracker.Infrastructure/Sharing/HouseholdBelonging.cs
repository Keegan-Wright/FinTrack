using FinanceTracker.Contracts;
using FinanceTracker.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// What Just me keeps of what can belong to someone in the household, see <see cref="IBelongsToHouseholdMember"/>.
/// The user's own and what's the household's as a whole stay, what belongs to anyone else goes.
/// </summary>
internal static class HouseholdBelonging
{
    /// <summary>
    /// Every household member that stands for <paramref name="userId"/>. Their own member, and each member in a
    /// linked person's household who is linked to them, so what a partner says belongs to them counts as theirs.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<IReadOnlySet<Guid>> YouAsMembersAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        List<Guid> ids = await context.HouseholdMembers.AsNoTracking()
            .Where(x => (x.UserId == userId && x.IsSelf) || x.LinkedUserId == userId)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    /// <summary>
    /// The members that stand for <paramref name="userId"/> when they chose Just me, see
    /// <see cref="YouAsMembersAsync"/>. Null when they see their whole household.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<IReadOnlySet<Guid>?> JustMeAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        bool justMe = await context.SharingSettings.AsNoTracking()
            .AnyAsync(x => x.UserId == userId && !x.IncludeShared, cancellationToken);

        if (!justMe)
        {
            return null;
        }

        return await YouAsMembersAsync(context, userId, cancellationToken);
    }

    /// <summary>
    /// Whether Just me keeps <paramref name="item"/>. The user's own stays unless it belongs to someone else in their
    /// household. Someone else's, shared with them, only stays when it belongs to them.
    /// </summary>
    /// <param name="item">What might be kept. Anything that can't belong to a member counts as the household's.</param>
    /// <param name="youAsMembers">The members that stand for the user, see <see cref="YouAsMembersAsync"/>. Null for
    /// none.</param>
    /// <param name="isOwn">Whether it's the user's own.</param>
    public static bool KeepsInJustMe(object item, IReadOnlySet<Guid>? youAsMembers, bool isOwn)
    {
        if (item is not IBelongsToHouseholdMember { BelongsToHouseholdMemberId: { } memberId })
        {
            return isOwn;
        }

        return youAsMembers?.Contains(memberId) ?? false;
    }

    /// <summary>
    /// Whether <paramref name="item"/> shows in <paramref name="view"/>. Everything does outside Just me.
    /// </summary>
    /// <param name="item">What might show.</param>
    /// <param name="view">The user's view.</param>
    /// <param name="isOwn">Whether it's the user's own.</param>
    public static bool IsInView(object item, AccountsInView view, bool isOwn)
    {
        ArgumentNullException.ThrowIfNull(view);

        return !view.IsJustMe || KeepsInJustMe(item, view.YouAsMembers, isOwn);
    }

    /// <summary>
    /// Says who <paramref name="item"/> belongs to, as its owner chose. Only the owner can, so when someone it's shared
    /// with saves it, it's left as it is.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="item">What's being saved.</param>
    /// <param name="userId">Who's saving it.</param>
    /// <param name="householdMemberId">One of the owner's household members, null for the household as a whole.
    /// </param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The member isn't in the owner's household.</exception>
    public static async Task BelongToAsync<T>(FinanceTrackerContext context, T item, Guid userId,
        Guid? householdMemberId, CancellationToken cancellationToken)
        where T : AggregateRoot, IBelongsToHouseholdMember
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(item);

        if (item.UserId != userId)
        {
            return;
        }

        if (householdMemberId is { } memberId &&
            !await context.HouseholdMembers.AnyAsync(x => x.Id == memberId && x.UserId == userId, cancellationToken))
        {
            throw new NotFoundException("No household member the user can see was found.");
        }

        item.BelongTo(householdMemberId);
    }
}
