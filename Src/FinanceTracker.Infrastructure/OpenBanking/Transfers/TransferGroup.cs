using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.OpenBanking.Transfers;

/// <summary>
/// The people whose transactions are matched together. A user, and everyone joined to them through accepted links
/// that share accounts, and theirs in turn. The same group whoever in it is matched, so every run comes to the same
/// decisions about a pair that spans two of them.
/// </summary>
/// <param name="UserIds">Everyone in the group, the user included.</param>
/// <param name="Pairing">Which of their accounts can pair across a link.</param>
/// <param name="HiddenAccountIds">The hidden copies of joint accounts, left out of matching as the shown copy stands
/// for both, apart from their transactions that fill a gap the shown copy missed.</param>
internal sealed record TransferGroup(
    IReadOnlyList<Guid> UserIds,
    TransferPairing Pairing,
    IReadOnlyList<Guid> HiddenAccountIds)
{
    /// <summary>
    /// The group's transactions, the hidden copies' aside unless they fill a gap.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    public IQueryable<BankTransaction> Transactions(FinanceTrackerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<Guid> hidden = HiddenAccountIds;

        return context.BankTransactions.OwnedByAny(UserIds)
            .Where(x => !hidden.Contains(x.AccountId) || x.FillsJointGap);
    }

    /// <summary>
    /// The group's accounts, the hidden copies aside.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    public IQueryable<BankAccount> Accounts(FinanceTrackerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<Guid> hidden = HiddenAccountIds;

        return context.BankAccounts.OwnedByAny(UserIds).Where(x => !hidden.Contains(x.Id));
    }

    /// <summary>
    /// <paramref name="userId"/>'s group, just them when nothing's shared with or by them.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<TransferGroup> ForAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        // Every account share in an accepted link, while the account is still its sharer's. A handful per household,
        // so they're all read and the group worked out here
        var shares = await (
                from share in context.Shares
                join link in context.UserLinks on share.LinkId equals link.Id
                join account in context.BankAccounts on share.ItemId equals account.Id
                where share.ItemType == ShareItemType.BankAccount
                      && link.Status == UserLinkStatus.Accepted
                      && account.UserId == share.UserId
                select new { AccountId = account.Id, SharedBy = share.UserId, link.UserId, link.InviteeId })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // A joint account is shared between its two people however it's shared otherwise, the shown copy with the
        // hidden copy's owner, and the hidden copy, while it fills a gap, with the shown copy's
        var joints = await (
                from joint in context.JointAccounts
                join link in context.UserLinks on joint.LinkId equals link.Id
                join shown in context.BankAccounts on joint.ShownAccountId equals shown.Id
                join hiddenCopy in context.BankAccounts on joint.HiddenAccountId equals hiddenCopy.Id
                where link.Status == UserLinkStatus.Accepted
                select new
                {
                    ShownId = shown.Id, ShownOwner = shown.UserId, HiddenId = hiddenCopy.Id,
                    HiddenOwner = hiddenCopy.UserId, link.UserId, link.InviteeId
                })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        shares.AddRange(joints.Select(static x => new
            { AccountId = x.ShownId, SharedBy = x.ShownOwner, x.UserId, x.InviteeId }));

        shares.AddRange(joints.Select(static x => new
            { AccountId = x.HiddenId, SharedBy = x.HiddenOwner, x.UserId, x.InviteeId }));

        List<Guid> hidden = await context.JointAccounts.AsNoTracking()
            .Select(static x => x.HiddenAccountId)
            .ToListAsync(cancellationToken);

        HashSet<Guid> group = [userId];
        Queue<Guid> toVisit = new([userId]);

        while (toVisit.TryDequeue(out Guid member))
        {
            foreach (var share in shares.Where(x => x.UserId == member || x.InviteeId == member))
            {
                Guid other = share.UserId == member ? share.InviteeId : share.UserId;

                if (group.Add(other))
                {
                    toVisit.Enqueue(other);
                }
            }
        }

        IEnumerable<(Guid AccountId, Guid SharedWith)> pairs = shares
            .Where(x => group.Contains(x.SharedBy))
            .Select(static x => (x.AccountId, x.SharedBy == x.UserId ? x.InviteeId : x.UserId));

        return new TransferGroup(group.ToList(), new TransferPairing(pairs), hidden);
    }
}
