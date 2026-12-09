using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.MoneyOwed;

/// <summary>
/// Ticks off the money a user expects back that has come in, see <see cref="MoneyBackMatcher"/>.
/// </summary>
internal static class MoneyBackWatch
{
    /// <summary>
    /// Ticks off what has come back among the user's money still to come, and saves.
    /// </summary>
    /// <param name="context">The context to read and save through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What came back.</returns>
    public static async Task<IReadOnlyList<MoneyBack>> TickOffWhatCameAsync(FinanceTrackerContext context,
        Guid userId, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<ExpectedMoney> all = await context.ExpectedMoney.OwnedBy(userId).ToListAsync(cancellationToken);
        List<ExpectedMoney> waiting = all.Where(static x => !x.IsBack).ToList();
        if (waiting.Count == 0)
        {
            return [];
        }

        // Money in can come on any account the user sees, from the first payment still waiting
        HashSet<Guid> used = UsedBy(all);

        // Nor money in that settled up with someone
        List<Guid?> settled = await context.Settlements.OwnedBy(userId)
            .Select(static x => x.TransactionId)
            .ToListAsync(cancellationToken);

        used.UnionWith(settled.OfType<Guid>());

        List<TransactionFacts> transactions = await ReadTransactionsFromAsync(context, userId,
            waiting.Min(static x => x.PaidOn), cancellationToken);

        IReadOnlyList<MoneyBack> found = MoneyBackMatcher.Match(waiting, transactions, used, timeZone);

        foreach (MoneyBack back in found)
        {
            back.Expected.CameBack(back.MoneyIn.Id, back.MoneyIn.OccurredAt.LocalDayIn(timeZone));
        }

        if (found.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return found;
    }

    /// <summary>
    /// The money in that already brought back something in <paramref name="expected"/>.
    /// </summary>
    /// <param name="expected">What the user expects back.</param>
    public static HashSet<Guid> UsedBy(IEnumerable<ExpectedMoney> expected) =>
        expected.Where(static x => x.BackTransactionId is not null)
            .Select(static x => x.BackTransactionId!.Value)
            .ToHashSet();

    /// <summary>
    /// Every transaction on the accounts the user sees from the day before <paramref name="from"/>, so a day where
    /// the user is that starts before midnight in UTC is all there.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="from">The first day wanted, where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<TransactionFacts>> ReadTransactionsFromAsync(FinanceTrackerContext context, Guid userId,
        DateOnly from, CancellationToken cancellationToken)
    {
        DateTime fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        AccountsInView view = await AccountScope.ResolveAllForAsync(context, userId, cancellationToken);
        return await TransactionFacts
            .Read(context.BankTransactions.InView(view)
                .WhereEncryptedDayWithin(x => x.OccurredAt, fromUtc, null, context))
            .ToListAsync(cancellationToken);
    }
}
