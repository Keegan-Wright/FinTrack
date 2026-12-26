namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Carries net worth forward month by month to the user's target age, in today's money. Cash grows at the cash rate
/// and by what's saved, each asset at its kind's rate and by what's added to it, and each debt falls by its payment.
/// Simulated runs with good and bad years give a range around it. An estimate, with no tax or pension rules.
/// </summary>
public static class NetWorthProjector
{
    /// <summary>
    /// How many simulated runs in 10 the range holds, the rest split evenly below and above it.
    /// </summary>
    public const int RangeInTen = 8;

    /// <summary>
    /// Where net worth gets to over <paramref name="months"/> months from <paramref name="thisMonth"/>.
    /// </summary>
    /// <param name="inputs">What it starts from today.</param>
    /// <param name="assumptions">How it expects things to go.</param>
    /// <param name="thisMonth">The first day of this month.</param>
    /// <param name="bornIn">The first day of the month the user was born.</param>
    /// <param name="months">How many months it runs.</param>
    public static ProjectionOutcome Project(ProjectionInputs inputs, ProjectionAssumptions assumptions,
        DateOnly thisMonth, DateOnly bornIn, int months)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(assumptions);
        ArgumentOutOfRangeException.ThrowIfNegative(months);

        ProjectionTimeline timeline = new(inputs, assumptions, thisMonth, bornIn, months);
        ProjectionGrowth growth = new(assumptions);
        ProjectionRun middle = new(inputs);
        ProjectionSimulation simulation = new(inputs, growth);

        ProjectionGoal? goal = assumptions.Goal;
        int? goalInTen = null;
        List<ProjectionYear> years = [Year(thisMonth, bornIn, timeline.Months[0], middle, simulation)];

        for (int month = 1; month <= months; month++)
        {
            ProjectionMonth step = timeline.Months[month];
            middle.Step(step, growth.Steady);
            simulation.Step(step);

            if (month % 12 == 0 || month == months)
            {
                years.Add(Year(thisMonth.AddMonths(month), bornIn, step, middle, simulation));
            }

            if (goal is not null && month == ProjectionTimeline.MonthsUntil(goal.Age, thisMonth, bornIn))
            {
                goalInTen = (int)Math.Round(simulation.ShareReaching(step, goal) * 10);
            }
        }

        ProjectionBreakdown breakdown = timeline.Breakdown(years[0].Middle, years[^1].Middle);

        return new ProjectionOutcome(years, timeline.Payoffs, breakdown, goalInTen);
    }

    /// <summary>
    /// The user's age in whole years on <paramref name="on"/>.
    /// </summary>
    /// <param name="bornIn">The first day of the month they were born.</param>
    /// <param name="on">The day.</param>
    public static int AgeOn(DateOnly bornIn, DateOnly on)
    {
        int age = on.Year - bornIn.Year;

        if (on.Month < bornIn.Month)
        {
            age--;
        }

        return age;
    }

    /// <summary>
    /// The figures at one point.
    /// </summary>
    private static ProjectionYear Year(DateOnly on, DateOnly bornIn, ProjectionMonth month, ProjectionRun middle,
        ProjectionSimulation simulation)
    {
        (double low, double high) = simulation.Range(month, RangeInTen);

        return new ProjectionYear(on, AgeOn(bornIn, on), ToMoney(low), ToMoney(middle.NetWorth(month)), ToMoney(high),
            ToMoney(middle.WithoutHome(month)));
    }

    /// <summary>
    /// An amount to the penny.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static decimal ToMoney(double amount) => Math.Round((decimal)amount, 2);
}
