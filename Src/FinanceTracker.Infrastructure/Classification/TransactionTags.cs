using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Classification;

/// <summary>
/// Tags a user puts on transactions, one at a time or in bulk. Their own tags, or those shared with them.
/// </summary>
internal static class TransactionTags
{
    /// <summary>
    /// The tags others chose to share with <paramref name="userId"/>, which they can use too.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<List<Guid>> SharedWithAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken) =>
        context.ChosenSharesWith(userId, ShareItemType.Classification)
            .Select(static x => x.ItemId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Those of <paramref name="ids"/> <paramref name="userId"/> can use, their own or shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="ids">The tags asked for.</param>
    /// <param name="sharedWithThem">The tags shared with them, see <see cref="SharedWithAsync"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static Task<List<CustomClassification>> UsableAsync(FinanceTrackerContext context, Guid userId,
        IReadOnlyCollection<Guid> ids, IReadOnlyCollection<Guid> sharedWithThem, CancellationToken cancellationToken) =>
        context.CustomClassifications
            .Where(x => ids.Contains(x.Id) && (x.UserId == userId || sharedWithThem.Contains(x.Id)))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Adds <paramref name="tags"/> to <paramref name="transaction"/>. The owner of a transaction someone else
    /// tags with their own tag is shared it, so they see what it's called.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who's tagging it.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tags">The tags, see <see cref="UsableAsync"/>.</param>
    /// <param name="sharedWithThem">The tags shared with them.</param>
    /// <param name="now">When.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The transaction is split, its parts take the tags.</exception>
    public static async Task AddAsync(FinanceTrackerContext context, Guid userId, BankTransaction transaction,
        IReadOnlyList<CustomClassification> tags, IReadOnlyCollection<Guid> sharedWithThem, DateTime now,
        CancellationToken cancellationToken)
    {
        foreach (CustomClassification tag in tags)
        {
            transaction.Classify(tag, userId, sharedWithThem);

            if (tag.UserId == userId)
            {
                await AnnotationShares.ShareWithOwnerAsync(context, userId, transaction, ShareItemType.Classification,
                    tag.Id, now, cancellationToken);
            }
        }

        context.RecordSharedChange(userId, transaction, SharedThing.Transaction, SharedChange.Changed);
    }

    /// <summary>
    /// Takes <paramref name="tagIds"/> off <paramref name="transaction"/>, those it has.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who's taking them off.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tagIds">The tags.</param>
    /// <returns>Whether it had any of them.</returns>
    /// <exception cref="InvalidOperationException">The transaction is split, its parts have the tags.</exception>
    public static bool Remove(FinanceTrackerContext context, Guid userId, BankTransaction transaction,
        IReadOnlyCollection<Guid> tagIds)
    {
        List<Guid> had = transaction.CustomClassificationIds.Where(tagIds.Contains).ToList();

        if (had.Count == 0)
        {
            return false;
        }

        foreach (Guid tagId in had)
        {
            transaction.Unclassify(tagId);
        }

        context.RecordSharedChange(userId, transaction, SharedThing.Transaction, SharedChange.Changed);

        return true;
    }
}
