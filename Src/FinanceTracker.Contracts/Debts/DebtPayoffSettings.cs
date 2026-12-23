using System.ComponentModel;

namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// The debt payoff plan the user chose.
/// </summary>
public class DebtPayoffSettings
{
    /// <summary>
    /// Which debt the extra goes to first.
    /// </summary>
    [Description("Avalanche pays the highest interest rate first, Snowball the smallest balance first")]
    public PayoffStrategy Strategy { get; set; } = PayoffStrategy.Avalanche;

    /// <summary>
    /// How much more than the debts' own payments goes towards them a month.
    /// </summary>
    [Description("How much more than the debts' own payments goes towards them a month")]
    public decimal Extra { get; set; }

    /// <summary>
    /// Whether mortgages are in the plan.
    /// </summary>
    [Description("Whether mortgages are in the plan")]
    public bool IncludeMortgages { get; set; }
}
