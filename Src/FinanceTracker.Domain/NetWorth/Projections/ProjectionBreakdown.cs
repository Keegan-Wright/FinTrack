namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What takes net worth from today's to the projection's end at the chosen growth, in today's money. The parts add up
/// to the end.
/// </summary>
/// <param name="Today">Net worth today.</param>
/// <param name="PaidIntoAssets">What's added to assets each month, e.g. a pension from the user's pay.</param>
/// <param name="Saved">What's saved as cash.</param>
/// <param name="DebtsPaidOff">How much less is owed at the end, in what it would buy today.</param>
/// <param name="FreedPayments">Paid off debts' payments, saved from then on.</param>
/// <param name="Withdrawn">What's taken out and spent, 0 or more.</param>
/// <param name="End">Net worth at the end.</param>
public sealed record ProjectionBreakdown(decimal Today, decimal PaidIntoAssets, decimal Saved, decimal DebtsPaidOff,
    decimal FreedPayments, decimal Withdrawn, decimal End)
{
    /// <summary>
    /// What growth above inflation adds, below 0 when it's under. Whatever the other parts don't account for.
    /// </summary>
    public decimal Growth => End - Today - PaidIntoAssets - Saved - DebtsPaidOff - FreedPayments + Withdrawn;

    /// <summary>
    /// The parts to the nearest pound, still adding up.
    /// </summary>
    public ProjectionBreakdown Rounded() => new(Math.Round(Today), Math.Round(PaidIntoAssets), Math.Round(Saved),
        Math.Round(DebtsPaidOff), Math.Round(FreedPayments), Math.Round(Withdrawn), Math.Round(End));
}
