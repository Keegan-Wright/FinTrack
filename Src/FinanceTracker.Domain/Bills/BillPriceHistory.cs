namespace FinanceTracker.Domain.Bills;

/// <summary>
/// Works out a bill's price changes from its past payments, for bills whose changes weren't kept as they happened.
/// </summary>
/// <remarks>
/// A change is where a payment moves past the bill's tolerance from the price before and the next payment stays at
/// the new price too, so a one-off odd payment isn't a change. Bills whose payments vary most of the time, e.g.
/// energy, get none, as their changes aren't prices.
/// </remarks>
public static class BillPriceHistory
{
    /// <summary>
    /// The fewest payments to work changes out from, a price before, a change and a payment confirming it.
    /// </summary>
    public const int FewestPayments = 3;

    /// <summary>
    /// The share of payments that can differ from the one before them while the bill's amounts still count as steady.
    /// </summary>
    public const decimal MostVaryingShare = 0.5m;

    /// <summary>
    /// The changes in <paramref name="payments"/>, each marked as from past payments.
    /// </summary>
    /// <param name="payments">Each period's day paid and amount paid, in any order. Unpaid periods are left out.
    /// </param>
    /// <param name="tolerancePercent">How far a payment can be from the price, as a percentage of it, and still be
    /// the same price.</param>
    public static IReadOnlyList<BillPriceChange> FromPayments(IEnumerable<(DateOnly On, decimal Paid)> payments,
        decimal tolerancePercent)
    {
        ArgumentNullException.ThrowIfNull(payments);

        List<(DateOnly On, decimal Paid)> paid = payments
            .Where(static x => x.Paid > 0)
            .OrderBy(static x => x.On)
            .ToList();

        if (paid.Count < FewestPayments || Varies(paid, tolerancePercent))
        {
            return [];
        }

        List<BillPriceChange> changes = [];
        decimal price = paid[0].Paid;
        for (int index = 1; index < paid.Count; index++)
        {
            (DateOnly on, decimal amount) = paid[index];
            if (IsSamePrice(price, amount, tolerancePercent))
            {
                continue;
            }

            // The last payment has nothing after it to confirm the change, a sync follows that one as it happens
            bool confirmed = index + 1 < paid.Count && IsSamePrice(amount, paid[index + 1].Paid, tolerancePercent);
            if (!confirmed)
            {
                continue;
            }

            changes.Add(new BillPriceChange(on, price, amount, FromPastPayments: true));
            price = amount;
        }

        return changes;
    }

    /// <summary>
    /// Whether more than <see cref="MostVaryingShare"/> of payments differ from the one before.
    /// </summary>
    /// <param name="paid">The payments, oldest first.</param>
    /// <param name="tolerancePercent">The bill's tolerance.</param>
    private static bool Varies(List<(DateOnly On, decimal Paid)> paid, decimal tolerancePercent)
    {
        int differing = 0;
        for (int index = 1; index < paid.Count; index++)
        {
            if (!IsSamePrice(paid[index - 1].Paid, paid[index].Paid, tolerancePercent))
            {
                differing++;
            }
        }

        return differing > (paid.Count - 1) * MostVaryingShare;
    }

    /// <summary>
    /// Whether <paramref name="amount"/> is within the tolerance of <paramref name="price"/>.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <param name="amount">The amount paid.</param>
    /// <param name="tolerancePercent">The bill's tolerance.</param>
    private static bool IsSamePrice(decimal price, decimal amount, decimal tolerancePercent) =>
        Math.Abs(amount - price) <= price * tolerancePercent / 100;
}
