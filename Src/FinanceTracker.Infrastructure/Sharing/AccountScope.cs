using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Sharing;

/// <inheritdoc cref="IAccountScope"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAccountScope>]
public sealed class AccountScope : IAccountScope
{
    private readonly ICurrentUser _currentUser;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    public AccountScope(ICurrentUser currentUser) => _currentUser = currentUser;

    /// <inheritdoc/>
    public async Task<AccountsInView> ResolveAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid userId = _currentUser.UserId;

        SharingSettings? settings = await context.SharingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        bool justMe = settings is { IncludeShared: false };

        return await ResolveAsync(context, userId, onlyChangeable: false, justMe, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<AccountsInView> ResolveAllAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        return ResolveAsync(context, _currentUser.UserId, onlyChangeable: false, justMe: false, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<AccountsInView> ResolveChangeableAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        return ResolveAsync(context, _currentUser.UserId, onlyChangeable: true, justMe: false, cancellationToken);
    }

    /// <summary>
    /// The accounts <paramref name="userId"/> can change, as <see cref="ResolveChangeableAsync"/> gives the current
    /// user, for work done on someone else's behalf, such as re-applying their rule after another person edited it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static Task<AccountsInView> ResolveChangeableForAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken) =>
        ResolveAsync(context, userId, onlyChangeable: true, justMe: false, cancellationToken);

    /// <summary>
    /// Every account <paramref name="userId"/> sees, as <see cref="ResolveAllAsync"/> gives the current user, for
    /// working out their figures the same way for someone they share with, such as what a shared debt owes.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static Task<AccountsInView> ResolveAllForAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken) =>
        ResolveAsync(context, userId, onlyChangeable: false, justMe: false, cancellationToken);

    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="onlyChangeable">Only the shared accounts they're allowed to change.</param>
    /// <param name="justMe">Only their own, and joint accounts they're one of the two of.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<AccountsInView> ResolveAsync(FinanceTrackerContext context, Guid userId,
        bool onlyChangeable, bool justMe, CancellationToken cancellationToken)
    {
        // Read once, every view needs to know which copies are hidden
        List<JointCopies> joints = await JointCopiesAsync(context, cancellationToken);
        List<Guid> hidden = joints.Select(static x => x.HiddenId).ToList();

        Dictionary<Guid, Guid> owners = [];
        HashSet<Guid> changeable = [];

        // Their copy of a joint account is hidden, the shown one is theirs to change as much as the other person's
        foreach (JointCopies joint in joints.Where(x => x.HiddenOwner == userId))
        {
            owners[joint.ShownId] = joint.ShownOwner;
            changeable.Add(joint.ShownId);
        }

        if (!justMe)
        {
            foreach ((Guid AccountId, Guid OwnerId, ShareMode Mode) share in
                     await SharesWithAsync(context, userId, onlyChangeable, cancellationToken))
            {
                if (hidden.Contains(share.AccountId))
                {
                    continue;
                }

                owners[share.AccountId] = share.OwnerId;

                if (share.Mode == ShareMode.AllowChanges)
                {
                    changeable.Add(share.AccountId);
                }
            }
        }

        List<Guid> ownIds = await context.BankAccounts.OwnedBy(userId).Select(static x => x.Id)
            .ToListAsync(cancellationToken);

        HashSet<Guid> ownHidden = ownIds.Intersect(hidden).ToHashSet();
        HashSet<Guid> ownShown = ownIds.Except(ownHidden).ToHashSet();

        List<JointCopies> filling = joints
            .Where(x => ownShown.Contains(x.ShownId) || owners.ContainsKey(x.ShownId))
            .ToList();

        // Another person's hidden copy filling in for an account here may move money to their private accounts
        Dictionary<Guid, Guid> othersAccounts = new(owners);

        foreach (JointCopies joint in filling.Where(x => x.HiddenOwner != userId))
        {
            othersAccounts[joint.HiddenId] = joint.HiddenOwner;
        }

        IReadOnlySet<Guid>? youAsMembers = null;

        if (justMe)
        {
            youAsMembers = await HouseholdBelonging.YouAsMembersAsync(context, userId, cancellationToken);
        }

        return new AccountsInView(userId, ownShown, owners, changeable,
            await OwnersWithPrivateAccountsAsync(context, othersAccounts, hidden, cancellationToken), ownHidden,
            filling.ToDictionary(static x => x.HiddenId, static x => x.ShownId), justMe, youAsMembers);
    }

    /// <summary>
    /// Every joint account's two copies and who owns each.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<JointCopies>> JointCopiesAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        var joints = await (
                from joint in context.JointAccounts
                join hiddenCopy in context.BankAccounts on joint.HiddenAccountId equals hiddenCopy.Id
                join shownCopy in context.BankAccounts on joint.ShownAccountId equals shownCopy.Id
                select new
                {
                    joint.HiddenAccountId, HiddenOwner = hiddenCopy.UserId, joint.ShownAccountId,
                    ShownOwner = shownCopy.UserId
                })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return joints
            .Select(static x => new JointCopies(x.HiddenAccountId, x.HiddenOwner, x.ShownAccountId, x.ShownOwner))
            .ToList();
    }

    /// <summary>
    /// The accounts the other person in an accepted link shares with them that are still that person's own, so a
    /// share left behind by an account changing hands never shows it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="onlyChangeable">Only the accounts they're allowed to change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<(Guid AccountId, Guid OwnerId, ShareMode Mode)>> SharesWithAsync(
        FinanceTrackerContext context, Guid userId, bool onlyChangeable, CancellationToken cancellationToken)
    {
        var shared = await (
                from share in context.Shares
                join link in context.UserLinks on share.LinkId equals link.Id
                join account in context.BankAccounts on share.ItemId equals account.Id
                where share.ItemType == ShareItemType.BankAccount
                      && link.Status == UserLinkStatus.Accepted
                      && (link.UserId == userId || link.InviteeId == userId)
                      && share.UserId != userId
                      && account.UserId == share.UserId
                      && (!onlyChangeable || share.Mode == ShareMode.AllowChanges)
                select new { AccountId = account.Id, OwnerId = account.UserId, share.Mode })
            .Distinct()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return shared.Select(static x => (x.AccountId, x.OwnerId, x.Mode)).ToList();
    }

    /// <summary>
    /// Which of the owners of <paramref name="shared"/> have other accounts, not among them, the hidden copies of
    /// joint accounts aside.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="shared">The accounts shared with the user.</param>
    /// <param name="hidden">The hidden copies of joint accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<IReadOnlySet<Guid>> OwnersWithPrivateAccountsAsync(FinanceTrackerContext context,
        Dictionary<Guid, Guid> shared, List<Guid> hidden, CancellationToken cancellationToken)
    {
        if (shared.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> ownerIds = shared.Values.Distinct().ToList();
        List<Guid> visibleIds = shared.Keys.ToList();

        List<Guid> withPrivate = await context.BankAccounts
            .Where(x => ownerIds.Contains(x.UserId) && !visibleIds.Contains(x.Id) && !hidden.Contains(x.Id))
            .Select(static x => x.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return withPrivate.ToHashSet();
    }
}
