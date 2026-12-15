using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.SettleUp;

/// <summary>
/// Reads what's owed between a user and each person in their household. Their own split parts and settlements, and
/// for a linked user, theirs too from their side. Joint accounts are left out, as their spending is already shared.
/// </summary>
internal static class SettleUpReader
{
    /// <summary>
    /// Each person with a balance. The user's household members, and linked users who have the user as one of theirs
    /// but aren't one of the user's.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="timeZone">Where the user is, for the days.</param>
    /// <param name="today">Today where the user is, how far back payments are offered from.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<SettleUpPersonBook>> ReadAsync(FinanceTrackerContext context, Guid userId,
        TimeZoneInfo timeZone, DateOnly today, CancellationToken cancellationToken)
    {
        // Not the user's own member, there's nothing to settle with themselves
        List<HouseholdMember> members = await context.HouseholdMembers.OwnedBy(userId).AsNoTracking()
            .Where(static x => !x.IsSelf)
            .ToListAsync(cancellationToken);
        HashSet<Guid> linkedTo = await LinkedUsersAsync(context, userId, cancellationToken);

        // The other side, linked users' members who are the user
        List<HouseholdMember> theirMembersForMe = await context.HouseholdMembers.AsNoTracking()
            .Where(x => x.LinkedUserId == userId)
            .ToListAsync(cancellationToken);
        theirMembersForMe = theirMembersForMe.Where(x => linkedTo.Contains(x.UserId)).ToList();

        List<Guid> ownMemberIds = members.ConvertAll(static x => x.Id);
        Dictionary<Guid, List<SettleUpEntry>> own =
            await EntriesAsync(context, userId, ownMemberIds, timeZone, cancellationToken);
        Dictionary<Guid, List<SettlementPayment>> payments =
            await PaymentsAsync(context, userId, ownMemberIds, timeZone, today, cancellationToken);

        Dictionary<Guid, List<SettleUpEntry>> theirs = [];
        foreach (IGrouping<Guid, HouseholdMember> byOwner in theirMembersForMe.GroupBy(static x => x.UserId))
        {
            Dictionary<Guid, List<SettleUpEntry>> ofOwner = await EntriesAsync(context, byOwner.Key,
                byOwner.Select(static x => x.Id).ToList(), timeZone, cancellationToken);
            theirs[byOwner.Key] = ofOwner.Values.SelectMany(static x => x).Select(static x => x.Mirrored()).ToList();
        }

        List<SettleUpPersonBook> people = [];
        foreach (HouseholdMember member in members)
        {
            bool linked = member.LinkedUserId is { } otherId && linkedTo.Contains(otherId);
            List<SettleUpEntry> entries = [.. own.GetValueOrDefault(member.Id, [])];
            if (linked)
            {
                entries.AddRange(theirs.GetValueOrDefault(member.LinkedUserId!.Value, []));
            }

            people.Add(new SettleUpPersonBook(member, $"{member.FirstName} {member.LastName}", linked,
                Newest(entries), payments.GetValueOrDefault(member.Id, [])));
        }

        // Linked users who keep a balance with the user, when the user has no member for them
        HashSet<Guid> covered = members.Where(x => x.LinkedUserId is { } id && linkedTo.Contains(id))
            .Select(static x => x.LinkedUserId!.Value)
            .ToHashSet();
        List<Guid> onlyTheirs = theirs.Keys.Where(x => !covered.Contains(x)).ToList();
        if (onlyTheirs.Count > 0)
        {
            Dictionary<Guid, string> names = (await context.Users.AsNoTracking()
                    .Where(x => onlyTheirs.Contains(x.Id))
                    .ToListAsync(cancellationToken))
                .ToDictionary(static x => x.Id, PersonNames.Full);
            foreach (Guid otherId in onlyTheirs)
            {
                people.Add(new SettleUpPersonBook(null, names.GetValueOrDefault(otherId, "Someone"), true,
                    Newest(theirs[otherId]), []));
            }
        }

        return people;
    }

    /// <summary>
    /// The users <paramref name="userId"/> is linked with now.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<HashSet<Guid>> LinkedUsersAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        List<UserLink> links = await context.UserLinks.AsNoTracking()
            .Where(x => (x.FirstOfPair == userId || x.SecondOfPair == userId) &&
                        x.Status == UserLinkStatus.Accepted)
            .ToListAsync(cancellationToken);
        return links.Select(x => x.OtherThan(userId)).ToHashSet();
    }

    /// <summary>
    /// What <paramref name="ownerId"/> shared with and settled with each of their <paramref name="memberIds"/>, from
    /// their side, by member.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="ownerId">Whose they are.</param>
    /// <param name="memberIds">The owner's household members.</param>
    /// <param name="timeZone">Where the user is, for the days.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, List<SettleUpEntry>>> EntriesAsync(FinanceTrackerContext context,
        Guid ownerId, List<Guid> memberIds, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        Dictionary<Guid, List<SettleUpEntry>> entries = memberIds.ToDictionary(static x => x, static _ =>
            new List<SettleUpEntry>());
        if (memberIds.Count == 0)
        {
            return entries;
        }

        List<Guid> accountIds = await AccountsOutsideJointAsync(context, ownerId, cancellationToken);
        List<BankTransaction> shared = await context.BankTransactions.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId) && x.Splits.Any(s => s.HouseholdMemberId != null))
            .ToListAsync(cancellationToken);

        foreach (BankTransaction transaction in shared)
        {
            DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);
            foreach (TransactionSplit part in transaction.MembersParts())
            {
                if (entries.TryGetValue(part.HouseholdMemberId!.Value, out List<SettleUpEntry>? ofMember))
                {
                    ofMember.Add(new SettleUpEntry(SettleUpEntryKind.YouShared, Math.Abs(part.Amount), day,
                        transaction.Description, part.Note, transaction.Id, null, false));
                }
            }
        }

        List<Settlement> settlements = await context.Settlements.OwnedBy(ownerId).AsNoTracking()
            .Where(x => memberIds.Contains(x.HouseholdMemberId))
            .ToListAsync(cancellationToken);
        foreach (Settlement settlement in settlements)
        {
            SettleUpEntryKind kind = settlement.Direction == SettlementDirection.TheyPaid
                ? SettleUpEntryKind.TheyPaid
                : SettleUpEntryKind.YouPaid;
            entries[settlement.HouseholdMemberId].Add(new SettleUpEntry(kind, settlement.Amount,
                settlement.SettledOn, null, settlement.Note, settlement.TransactionId, settlement.Id, false,
                settlement.Automatic));
        }

        return entries;
    }

    /// <summary>
    /// Booked payments from the last <see cref="SettleUpBook.OfferDays"/> between the user and each of their
    /// <paramref name="memberIds"/>, recognised as theirs, that no settlement or money back used and the user didn't
    /// dismiss, by member.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="memberIds">The user's household members.</param>
    /// <param name="timeZone">Where the user is, for the days.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, List<SettlementPayment>>> PaymentsAsync(
        FinanceTrackerContext context, Guid userId, List<Guid> memberIds, TimeZoneInfo timeZone, DateOnly today,
        CancellationToken cancellationToken)
    {
        if (memberIds.Count == 0)
        {
            return [];
        }

        HashSet<Guid> used = await UsedPaymentsAsync(context, userId, cancellationToken);
        List<Guid> accountIds = await AccountsOutsideJointAsync(context, userId, cancellationToken);
        DateOnly from = today.AddDays(-SettleUpBook.OfferDays);
        DateTime fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);

        // Dates are encrypted, so the day index narrows them and the decrypted dates give the exact range
        List<BankTransaction> recent = await context.BankTransactions.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .WhereEncryptedDayWithin(x => x.OccurredAt, fromUtc, null, context)
            .ToListAsync(cancellationToken);

        return recent
            .Where(x => !x.IsPending && !used.Contains(x.Id) && x.OccurredAt.LocalDayIn(timeZone) >= from &&
                        x.Transfer?.PartnerHouseholdMemberId is { } memberId && memberIds.Contains(memberId))
            .GroupBy(static x => x.Transfer!.PartnerHouseholdMemberId!.Value)
            .ToDictionary(static x => x.Key, x => x.Select(y => PaymentOf(y, timeZone)).ToList());
    }

    /// <summary>
    /// The payments a settlement or money back already used, or the user dismissed.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<HashSet<Guid>> UsedPaymentsAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        List<Guid?> settled = await context.Settlements.OwnedBy(userId)
            .Select(static x => x.TransactionId)
            .ToListAsync(cancellationToken);
        List<Guid?> moneyBack = await context.ExpectedMoney.OwnedBy(userId)
            .Select(static x => x.BackTransactionId)
            .ToListAsync(cancellationToken);
        List<Guid> dismissed = await context.DismissedSettlementPayments.OwnedBy(userId)
            .Select(static x => x.TransactionId)
            .ToListAsync(cancellationToken);

        return [.. settled.OfType<Guid>(), .. moneyBack.OfType<Guid>(), .. dismissed];
    }

    /// <summary>
    /// <paramref name="ownerId"/>'s own accounts, those in a joint account left out.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="ownerId">Whose accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<Guid>> AccountsOutsideJointAsync(FinanceTrackerContext context, Guid ownerId,
        CancellationToken cancellationToken)
    {
        List<Guid> own = await context.BankAccounts.OwnedBy(ownerId)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken);
        List<JointAccount> joint = await context.JointAccounts.AsNoTracking()
            .Where(x => own.Contains(x.ShownAccountId) || own.Contains(x.HiddenAccountId))
            .ToListAsync(cancellationToken);
        HashSet<Guid> inJoint = joint.SelectMany(static x => new[] { x.ShownAccountId, x.HiddenAccountId })
            .ToHashSet();

        return own.Where(x => !inJoint.Contains(x)).ToList();
    }

    /// <summary>
    /// A payment as one that may settle up.
    /// </summary>
    /// <param name="transaction">The payment.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static SettlementPayment PaymentOf(BankTransaction transaction, TimeZoneInfo timeZone)
    {
        SettlementDirection direction = transaction.Amount > 0
            ? SettlementDirection.TheyPaid
            : SettlementDirection.YouPaid;
        return new SettlementPayment(transaction.Id, Math.Abs(transaction.Amount),
            transaction.OccurredAt.LocalDayIn(timeZone), transaction.Description, direction);
    }

    /// <summary>
    /// <paramref name="entries"/> newest first.
    /// </summary>
    /// <param name="entries">The entries.</param>
    private static List<SettleUpEntry> Newest(IEnumerable<SettleUpEntry> entries) =>
        entries.OrderByDescending(static x => x.On).ToList();
}
