namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// A plan for paying off all the debts, each way of paying side by side and the order of the chosen one.
/// </summary>
/// <param name="Extra">The extra a month on top of the debts' own payments.</param>
/// <param name="Chosen">The way the user chose, highest rate first or smallest balance first.</param>
/// <param name="HighestRateFirst">Paying the extra off the highest interest rate first.</param>
/// <param name="SmallestBalanceFirst">Paying the extra off the smallest balance first.</param>
/// <param name="AsTheyAre">Each debt on its own payment, with no extra.</param>
/// <param name="Order">The chosen way's debts, in the order they're paid off.</param>
public sealed record DebtPlan(decimal Extra, string Chosen, DebtPlanWay HighestRateFirst,
    DebtPlanWay SmallestBalanceFirst, DebtPlanWay AsTheyAre, List<DebtPlanStep> Order)
{
    /// <summary>
    /// What the plan assumes, for the model to pass on.
    /// </summary>
    public const string Assumes = "Each debt keeps today's rate, including after a mortgage deal ends. A paid off " +
                                  "debt's payment moves to the next. The saved plan sets the payday allocation.";

    /// <summary>
    /// The debt the extra goes to first, null when nothing's owed.
    /// </summary>
    public string? ExtraGoesTo { get; init; }

    /// <summary>
    /// How many mortgages were left out, as the user chose.
    /// </summary>
    public int MortgagesLeftOut { get; init; }

    /// <summary>
    /// Whether this is the user's saved plan, false for an extra being tried.
    /// </summary>
    public bool IsSaved { get; init; }

    /// <summary>
    /// What the plan assumes.
    /// </summary>
    public string Note { get; init; } = Assumes;
}
