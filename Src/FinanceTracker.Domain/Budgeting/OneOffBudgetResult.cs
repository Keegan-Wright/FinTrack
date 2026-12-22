namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// How a one-off <see cref="Budget"/> is doing, from <see cref="BudgetCalculator.ForOneOff"/>.
/// </summary>
/// <param name="Total">What can be spent over all of it.</param>
/// <param name="Spent">Money out less refunds from the day it counts from, pending included, never below 0.</param>
/// <param name="PaidBefore">How much of <see cref="Spent"/> was spent before its first day, e.g. flights booked
/// ahead, never below 0.</param>
/// <param name="Pending">How much of <see cref="Spent"/> is still pending.</param>
/// <param name="DaysIn">How many of its days have begun, today included. None before it starts, all once it's
/// ended.</param>
/// <param name="Days">How many days it has.</param>
public sealed record OneOffBudgetResult(
    decimal Total,
    decimal Spent,
    decimal PaidBefore,
    decimal Pending,
    int DaysIn,
    int Days)
{
    /// <summary>
    /// What's left, negative when overspent.
    /// </summary>
    public decimal Remaining => Total - Spent;

    /// <summary>
    /// Whether its first day is still to come.
    /// </summary>
    public bool IsUpcoming => DaysIn == 0;

    /// <summary>
    /// Whether its last day has passed, or is today.
    /// </summary>
    public bool HasEnded => DaysIn == Days;

    /// <summary>
    /// What's been spent since its first day.
    /// </summary>
    public decimal SpentDuring => Math.Max(0, Spent - PaidBefore);

    /// <summary>
    /// How many days in before <see cref="GoingOver"/> can be true, so a big spend on the first days doesn't look like
    /// a pace. A third of a short trip's days, at least 1, and never more than a month's
    /// <see cref="BudgetMonthResult.PaceSettlesAfterDays"/>.
    /// </summary>
    public int PaceSettlesAfterDays => Math.Clamp(Days / 3, 1, BudgetMonthResult.PaceSettlesAfterDays);

    /// <summary>
    /// What spending at a steady pace over its days would have reached by today, on top of what was paid before. All
    /// of the total once it's ended, and only what was paid before until it starts.
    /// </summary>
    public decimal ExpectedByNow
    {
        get
        {
            decimal leftForItsDays = Math.Max(0, Total - PaidBefore);

            return PaidBefore + Math.Round(leftForItsDays * DaysIn / Days, 2);
        }
    }

    /// <summary>
    /// Whether spending is no further along than a steady pace would be by today.
    /// </summary>
    public bool OnPace => Spent <= ExpectedByNow;

    /// <summary>
    /// What spending at the pace of its days so far comes to by its last day, with what was paid before. What's spent
    /// before it starts and once it's ended.
    /// </summary>
    public decimal OnPaceFor
    {
        get
        {
            if (DaysIn <= 0 || DaysIn >= Days)
            {
                return Spent;
            }

            return PaidBefore + Math.Round(SpentDuring * Days / DaysIn, 2);
        }
    }

    /// <summary>
    /// Whether the pace so far goes over the total by its last day, while it's running and not over yet, once
    /// <see cref="PaceSettlesAfterDays"/> have begun.
    /// </summary>
    public bool GoingOver => DaysIn >= PaceSettlesAfterDays && DaysIn < Days && Remaining >= 0 && OnPaceFor > Total;
}
