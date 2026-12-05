namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// How a <see cref="Budget"/> is doing in one month, from <see cref="BudgetCalculator"/>.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Limit">That month's limit.</param>
/// <param name="CarriedIn">Brought from the month before by the rollover mode, negative when overspending was.</param>
/// <param name="Spent">Money out less refunds, pending included, never below 0.</param>
/// <param name="Pending">How much of <see cref="Spent"/> is still pending.</param>
/// <param name="ExpectedByNow">What spending at a steady pace through the month would have reached by today, all of
/// <see cref="Available"/> for a past month and nothing for a future one.</param>
/// <param name="DaysIn">How many of the period's days have begun, today included, all of them for a past month and
/// none for a future one.</param>
/// <param name="Days">How many days the period has.</param>
public sealed record BudgetMonthResult(
    BudgetMonth Month,
    decimal Limit,
    decimal CarriedIn,
    decimal Spent,
    decimal Pending,
    decimal ExpectedByNow,
    int DaysIn,
    int Days)
{
    /// <summary>
    /// How many days into the period before <see cref="GoingOver"/> can be true, so a big spend on its first days
    /// doesn't look like a pace.
    /// </summary>
    public const int PaceSettlesAfterDays = 5;

    /// <summary>
    /// Money moved to it this month less money moved from it, see <see cref="BudgetMove"/>. Negative when more went out
    /// than came in.
    /// </summary>
    public decimal Moved { get; init; }

    /// <summary>
    /// What can be spent this month, the limit, what was carried in and what was moved.
    /// </summary>
    public decimal Available => Limit + CarriedIn + Moved;

    /// <summary>
    /// What's left, negative when overspent.
    /// </summary>
    public decimal Remaining => Available - Spent;

    /// <summary>
    /// Whether spending is no further along than a steady pace would be by today.
    /// </summary>
    public bool OnPace => Spent <= ExpectedByNow;

    /// <summary>
    /// What spending at the pace so far comes to by the end of the period, what's spent for a past month and a future
    /// one.
    /// </summary>
    public decimal OnPaceFor
    {
        get
        {
            if (DaysIn <= 0 || DaysIn >= Days)
            {
                return Spent;
            }

            return Math.Round(Spent * Days / DaysIn, 2);
        }
    }

    /// <summary>
    /// Whether the pace so far goes over what's available by the end of the period, while it isn't over yet, once
    /// <see cref="PaceSettlesAfterDays"/> have begun.
    /// </summary>
    public bool GoingOver => DaysIn >= PaceSettlesAfterDays && DaysIn < Days && Remaining >= 0 &&
                             OnPaceFor > Available;
}
