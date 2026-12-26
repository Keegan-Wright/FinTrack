using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// What takes net worth from today's to a projection's end at the chosen growth, in today's money. Everything but
/// <see cref="Withdrawn"/>, which is taken off, is added to today's.
/// </summary>
public class ProjectionBreakdown
{
    /// <summary>
    /// Net worth today.
    /// </summary>
    [Description("Net worth today")]
    public decimal Today { get; init; }

    /// <summary>
    /// What's added to assets each month, added up.
    /// </summary>
    [Description("What's added to assets each month, added up")]
    public decimal PaidIntoAssets { get; init; }

    /// <summary>
    /// What's saved as cash, added up.
    /// </summary>
    [Description("What's saved as cash, added up")]
    public decimal Saved { get; init; }

    /// <summary>
    /// What growth above inflation adds, below 0 when it's under.
    /// </summary>
    [Description("What growth above inflation adds, below 0 when it's under")]
    public decimal Growth { get; init; }

    /// <summary>
    /// How much less is owed at the end.
    /// </summary>
    [Description("How much less is owed at the end")]
    public decimal DebtsPaidOff { get; init; }

    /// <summary>
    /// Paid off debts' payments, saved from then on.
    /// </summary>
    [Description("Paid off debts' payments, saved from then on")]
    public decimal FreedPayments { get; init; }

    /// <summary>
    /// What's taken out and spent.
    /// </summary>
    [Description("What's taken out and spent")]
    public decimal Withdrawn { get; init; }

    /// <summary>
    /// Net worth at the end.
    /// </summary>
    [Description("Net worth at the end")]
    public decimal End { get; init; }

    /// <summary>
    /// The parts between today's and the end in the order they're shown, those of nothing left out.
    /// </summary>
    public IReadOnlyList<ProjectionPart> Parts()
    {
        List<ProjectionPart> parts =
        [
            new("Paid into your assets", "What's added each month, like into a pension", PaidIntoAssets),
            new("Saved in cash", "What's saved each month", Saved),
            new("Growth above inflation", "On what you have and what you add", Growth),
            new("Debts going down", "Paid off, and worth less as prices rise", DebtsPaidOff),
            new("Debt payments you no longer make", "Saved once each debt is paid off", FreedPayments),
            new("Withdrawals", "Taken out and spent", -Withdrawn)
        ];

        return parts.Where(static x => x.Amount != 0).ToList();
    }
}
