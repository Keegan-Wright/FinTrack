using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Sharing;
using DomainBill = FinanceTracker.Domain.Bills.Bill;

namespace FinanceTracker.Infrastructure.Bills;

/// <summary>
/// Saying which bill a transaction pays, one at a time or in bulk.
/// </summary>
internal static class BillPayments
{
    /// <summary>
    /// Says <paramref name="transaction"/> pays <paramref name="bill"/>, or no bill. A user's own bill is shared with
    /// the transaction's owner, so they see what it's called.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who says so.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="bill">The bill as the user sees it, null for none.</param>
    /// <param name="now">When.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task PayAsync(FinanceTrackerContext context, Guid userId, BankTransaction transaction,
        VisibleItem<DomainBill>? bill, DateTime now, CancellationToken cancellationToken)
    {
        if (bill is null)
        {
            transaction.PayNoBill(now);
        }
        else
        {
            transaction.PayBill(bill.Item, userId, now, sharedWithThem: !bill.IsOwn);

            if (bill.IsOwn)
            {
                await AnnotationShares.ShareWithOwnerAsync(context, userId, transaction, ShareItemType.Bill,
                    bill.Item.Id, now, cancellationToken);
            }
        }

        context.RecordSharedChange(userId, transaction, SharedThing.Transaction, SharedChange.Changed);
    }
}
