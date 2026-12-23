using System.ComponentModel;

namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// When a set of debts is paid off one way, all together and each one.
/// </summary>
public class DebtPayoffOutcome
{
    /// <summary>
    /// The month the last one's paid off, null when one never is.
    /// </summary>
    [Description("When the last debt is paid off, null when one never is")]
    public DateOnly? DebtFreeOn { get; init; }

    /// <summary>
    /// How many months until then, null when one's never paid off.
    /// </summary>
    [Description("How many months until debt free")]
    public int? Months { get; init; }

    /// <summary>
    /// The interest paid on all of them until then, null when one's never paid off.
    /// </summary>
    [Description("The interest paid on all of them until debt free")]
    public decimal? Interest { get; init; }

    /// <summary>
    /// The debt the extra, and each cleared debt's payment, goes to first. Null when nothing's owed, or when each debt
    /// keeps only its own payment.
    /// </summary>
    [Description("The debt the extra goes to first")]
    public Guid? ExtraGoesTo { get; init; }

    /// <summary>
    /// Each debt, in the order they're paid off.
    /// </summary>
    [Description("Each debt, in the order they're paid off")]
    public List<DebtPayoffItem> Debts { get; init; } = [];
}
