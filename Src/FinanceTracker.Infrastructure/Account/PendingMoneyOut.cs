using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Account;

/// <summary>
/// The money still pending out of each account in view, see <see cref="PendingBalance"/>.
/// </summary>
internal static class PendingMoneyOut
{
    /// <summary>
    /// The money pending out of each account in <paramref name="view"/>, as a positive amount, by the account it's
    /// shown as. Accounts with nothing pending aren't in it.
    /// </summary>
    /// <remarks>
    /// Pending isn't encrypted, so only pending rows are read. Their amounts are, so they're added up once decrypted.
    /// </remarks>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts in the user's view.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, decimal>> ByAccountAsync(FinanceTrackerContext context,
        AccountsInView view, CancellationToken cancellationToken)
    {
        List<BankTransaction> pending = await context.BankTransactions.InView(view)
            .Where(static x => x.IsPending)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return pending.GroupBy(x => view.ShownAs(x.AccountId))
            .Select(static x => (AccountId: x.Key, Out: PendingBalance.PendingOut(x)))
            .Where(static x => x.Out > 0)
            .ToDictionary(static x => x.AccountId, static x => x.Out);
    }
}
