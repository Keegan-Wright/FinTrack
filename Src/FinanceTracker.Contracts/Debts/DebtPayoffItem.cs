using System.ComponentModel;

namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// One debt in a payoff plan, and when the plan clears it.
/// </summary>
public class DebtPayoffItem
{
    /// <summary>
    /// The debt.
    /// </summary>
    [Description("The debt's id")]
    public Guid DebtId { get; init; }

    /// <summary>
    /// The debt's name.
    /// </summary>
    [Description("The debt's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What's owed today.
    /// </summary>
    [Description("What's owed today")]
    public decimal Owed { get; init; }

    /// <summary>
    /// The yearly interest rate, as a percentage.
    /// </summary>
    [Description("The yearly interest rate, as a percentage")]
    public decimal InterestRate { get; init; }

    /// <summary>
    /// What's paid towards it a month without the plan.
    /// </summary>
    [Description("What's paid towards it a month without the plan")]
    public decimal MonthlyPayment { get; init; }

    /// <summary>
    /// What the plan pays towards it this month, its own payment and any extra, never more than what's owed.
    /// </summary>
    [Description("What the plan pays towards it this month, its own payment and any extra")]
    public decimal ThisMonth { get; init; }

    /// <summary>
    /// When a mortgage's deal ends, null when it isn't one or the user doesn't say. The plan keeps today's rate after
    /// it.
    /// </summary>
    [Description("When a mortgage's deal ends, the plan keeping today's rate after it")]
    public DateOnly? DealEndsOn { get; init; }

    /// <summary>
    /// When the plan pays it off and the interest paid until then.
    /// </summary>
    [Description("When the plan pays it off")]
    public required DebtForecast Forecast { get; init; }
}
