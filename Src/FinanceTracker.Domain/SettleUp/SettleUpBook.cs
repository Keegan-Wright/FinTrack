namespace FinanceTracker.Domain.SettleUp;

/// <summary>
/// Works out what's owed between the user and a household member, and which payments may settle it.
/// </summary>
public static class SettleUpBook
{
    /// <summary>
    /// How many days back a payment can be and still be offered.
    /// </summary>
    public const int OfferDays = 60;

    /// <summary>
    /// What the member owes the user, below 0 when the user owes the member.
    /// </summary>
    /// <param name="entries">Everything between them, from both sides.</param>
    public static decimal Balance(IEnumerable<SettleUpEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return entries.Sum(static x => x.Effect);
    }

    /// <summary>
    /// The payments that could settle what's owed, oldest first. Money in from the member when they owe, and money
    /// out to them when the user owes. Only payments no more than what's owed, made on or after the day it started
    /// being owed, so regular money between them isn't taken for settling up. Between linked users only the one paid
    /// records it, so money out isn't offered, as the other side sees it come in.
    /// </summary>
    /// <param name="entries">Everything between them, from both sides.</param>
    /// <param name="payments">The payments between them not yet used or dismissed.</param>
    /// <param name="linked">Whether the member is a linked user, who records their own side.</param>
    public static IReadOnlyList<SettlementPayment> Offers(IReadOnlyCollection<SettleUpEntry> entries,
        IEnumerable<SettlementPayment> payments, bool linked)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(payments);

        decimal balance = Balance(entries);
        SettlementDirection? settles = Settles(balance, linked);

        if (settles is not { } direction)
        {
            return [];
        }

        decimal owed = Math.Abs(balance);
        DateOnly since = OwedSince(entries);

        return payments
            .Where(x => x.Direction == direction && x.Amount <= owed && x.On >= since)
            .OrderBy(static x => x.On)
            .ThenBy(static x => x.TransactionId)
            .ToList();
    }

    /// <summary>
    /// The day what's owed now started, the first entry after the last time they were square or it changed sides.
    /// </summary>
    /// <param name="entries">Everything between them, from both sides.</param>
    private static DateOnly OwedSince(IEnumerable<SettleUpEntry> entries)
    {
        decimal running = 0;
        DateOnly? since = null;

        foreach (SettleUpEntry entry in entries.OrderBy(static x => x.On))
        {
            decimal before = running;
            running += entry.Effect;

            if (since is null || Math.Sign(before) != Math.Sign(running))
            {
                since = entry.On;
            }

            if (running == 0)
            {
                since = null;
            }
        }

        return since ?? DateOnly.MaxValue;
    }

    /// <summary>
    /// The first of <paramref name="offers"/> for exactly what's owed, which settles it on its own, null when none is.
    /// </summary>
    /// <param name="balance">What the member owes the user, below 0 when the user owes.</param>
    /// <param name="offers">The payments offered, oldest first, see <see cref="Offers"/>.</param>
    public static SettlementPayment? ExactMatch(decimal balance, IEnumerable<SettlementPayment> offers)
    {
        ArgumentNullException.ThrowIfNull(offers);

        decimal owed = Math.Abs(balance);

        return offers.FirstOrDefault(x => x.Amount == owed);
    }

    /// <summary>
    /// Which way a payment would have to go to settle <paramref name="balance"/>, null when nothing settles it.
    /// </summary>
    /// <param name="balance">What the member owes the user, below 0 when the user owes.</param>
    /// <param name="linked">Whether the member is a linked user.</param>
    private static SettlementDirection? Settles(decimal balance, bool linked)
    {
        if (balance > 0)
        {
            return SettlementDirection.TheyPaid;
        }

        if (balance < 0 && !linked)
        {
            return SettlementDirection.YouPaid;
        }

        return null;
    }
}
