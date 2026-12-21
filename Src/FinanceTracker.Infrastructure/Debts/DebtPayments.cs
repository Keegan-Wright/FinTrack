using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using DomainDebt = FinanceTracker.Domain.Debts.Debt;

namespace FinanceTracker.Infrastructure.Debts;

/// <summary>
/// Saying which debt a transaction pays off, one at a time or in bulk.
/// </summary>
internal static class DebtPayments
{
    /// <summary>
    /// Says <paramref name="transaction"/> pays off <paramref name="debt"/>, or no debt. A user's own debt is shared
    /// with the transaction's owner, so they see what it's called.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who says so.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="debt">The debt as the user sees it, null for none.</param>
    /// <param name="now">When.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task PayAsync(FinanceTrackerContext context, Guid userId, BankTransaction transaction,
        VisibleItem<DomainDebt>? debt, DateTime now, CancellationToken cancellationToken)
    {
        if (debt is null)
        {
            transaction.PayNoDebt(now);
        }
        else
        {
            transaction.PayDebt(debt.Item, userId, now, sharedWithThem: !debt.IsOwn);

            if (debt.IsOwn)
            {
                await AnnotationShares.ShareWithOwnerAsync(context, userId, transaction, ShareItemType.Debt,
                    debt.Item.Id, now, cancellationToken);
            }
        }

        context.RecordSharedChange(userId, transaction, SharedThing.Transaction, SharedChange.Changed);
    }
}
