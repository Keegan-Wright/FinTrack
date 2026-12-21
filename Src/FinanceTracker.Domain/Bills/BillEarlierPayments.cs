namespace FinanceTracker.Domain.Bills;

/// <summary>
/// Finds a bill's payments from before it started. Banks only give a direct debit's last payment, so its bill starts
/// there and the ones before are never linked to it, though they say what it used to cost.
/// </summary>
public static class BillEarlierPayments
{
    /// <summary>
    /// The payments on the bill's schedule before <see cref="Bill.StartsOn"/>, at most one for each due date, newest
    /// first. Followed back one due date at a time, each within <see cref="BillMatcher.AmountBandPercent"/> of the one
    /// after it, so a price that rose over the years is still found.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="payments">The money out to its payee from its account that isn't linked to a bill.</param>
    public static IReadOnlyList<UnlinkedPayment> Find(Bill bill, IEnumerable<UnlinkedPayment> payments)
    {
        ArgumentNullException.ThrowIfNull(bill);
        ArgumentNullException.ThrowIfNull(payments);

        IEnumerable<IGrouping<DateOnly, UnlinkedPayment>> byDue = payments
            .GroupBy(x => bill.NearestDue(x.On))
            .Where(x => x.Key < bill.StartsOn)
            .OrderByDescending(static x => x.Key);

        List<UnlinkedPayment> found = [];
        decimal price = bill.ExpectedOn(bill.StartsOn);

        foreach (IGrouping<DateOnly, UnlinkedPayment> due in byDue)
        {
            UnlinkedPayment? closest = due
                .Where(x => Math.Abs(x.On.DayNumber - due.Key.DayNumber) <= BillMatcher.WindowDays)
                .Where(x => Math.Abs(x.Paid - price) * 100 <= price * BillMatcher.AmountBandPercent)
                .OrderBy(x => Math.Abs(x.Paid - price))
                .ThenBy(x => Math.Abs(x.On.DayNumber - due.Key.DayNumber))
                .FirstOrDefault();

            if (closest is null)
            {
                continue;
            }

            found.Add(closest);
            price = closest.Paid;
        }

        return found;
    }
}
