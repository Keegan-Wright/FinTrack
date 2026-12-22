using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Everything paid on a bill, those linked to it and those from before it started, see
/// <see cref="BillEarlierPayments"/>.
/// </summary>
/// <param name="Bill">The bill.</param>
/// <param name="Payments">Each period's day paid and amount paid, oldest first, with at least one.</param>
/// <param name="TransactionIds">The transactions that paid it.</param>
internal sealed record BillPaymentHistory(
    Bill Bill,
    IReadOnlyList<(DateOnly On, decimal Paid)> Payments,
    IReadOnlyList<Guid> TransactionIds)
{
    /// <summary>
    /// The payments of each of <paramref name="bills"/>, those without any left out. A payment from before a bill
    /// started is only counted for one bill.
    /// </summary>
    /// <param name="bills">The bills.</param>
    /// <param name="transactions">The transactions that match the filters.</param>
    /// <param name="links">Which bill each transaction pays.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static List<BillPaymentHistory> Build(IEnumerable<Bill> bills,
        IReadOnlyCollection<ITransactionFacts> transactions, IReadOnlyDictionary<Guid, BillLink> links,
        TimeZoneInfo timeZone)
    {
        ILookup<Guid?, ITransactionFacts> linked = transactions
            .Where(x => links.GetValueOrDefault(x.Id)?.BillId is not null)
            .ToLookup(x => links[x.Id].BillId);

        ILookup<Guid, ITransactionFacts> open = transactions
            .Where(x => decimal.IsNegative(x.Amount) && links.GetValueOrDefault(x.Id) is { IsDecided: false })
            .ToLookup(static x => x.AccountId);

        HashSet<Guid> counted = [];
        List<BillPaymentHistory> histories = [];

        foreach (Bill bill in bills)
        {
            List<ITransactionFacts> paying = linked[bill.Id].ToList();

            IEnumerable<UnlinkedPayment> candidates = open[bill.AccountId]
                .Where(x => !counted.Contains(x.Id) && IsPaidTo(bill, x, links[x.Id]))
                .Select(x => new UnlinkedPayment(x.Id, x.OccurredAt.LocalDayIn(timeZone), -x.Amount));

            IReadOnlyList<UnlinkedPayment> earlier = BillEarlierPayments.Find(bill, candidates);
            counted.UnionWith(earlier.Select(static x => x.TransactionId));

            List<(DateOnly On, decimal Paid)> payments = ByPeriod(bill, paying, timeZone)
                .Concat(earlier.Select(static x => (x.On, x.Paid)))
                .OrderBy(static x => x.On)
                .ToList();

            if (payments.Count > 0)
            {
                histories.Add(new BillPaymentHistory(bill, payments,
                    [.. paying.Select(static x => x.Id), .. earlier.Select(static x => x.TransactionId)]));
            }
        }

        return histories;
    }

    /// <summary>
    /// What was paid for each of the bill's due dates, less refunds. Those refunded in full are left out.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="paying">The transactions linked to it.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static IEnumerable<(DateOnly On, decimal Paid)> ByPeriod(Bill bill, List<ITransactionFacts> paying,
        TimeZoneInfo timeZone) =>
        paying
            .GroupBy(x => bill.NearestDue(x.OccurredAt.LocalDayIn(timeZone)))
            .Select(x => (On: x.Max(y => y.OccurredAt.LocalDayIn(timeZone)), Paid: -x.Sum(static y => y.Amount)))
            .Where(static x => x.Paid > 0);

    /// <summary>
    /// Whether <paramref name="transaction"/> is to the bill's payee.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="link">Who the bank says it's to.</param>
    private static bool IsPaidTo(Bill bill, ITransactionFacts transaction, BillLink link) =>
        BillMatcher.IsPaidTo(bill, transaction.Description, link.MerchantName, link.CounterParty);
}
