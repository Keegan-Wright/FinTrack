namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// Carries net worth forward month by month to the user's target age, in today's money. Cash grows at the cash rate
/// and by what's saved, each asset at its kind's rate and by what's added to it, and each debt falls by its payment.
/// A band runs alongside, every growth rate 2 points lower and higher. An estimate, with no tax or pension rules.
/// </summary>
public static class NetWorthProjector
{
    /// <summary>
    /// How many points either side of the chosen growth the band runs.
    /// </summary>
    public const decimal BandPoints = 2;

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

        ProjectionRun low = new(inputs, assumptions, -BandPoints);
        ProjectionRun middle = new(inputs, assumptions, 0);
        ProjectionRun high = new(inputs, assumptions, BandPoints);

        List<ProjectionYear> years = [Year(thisMonth, bornIn, low, middle, high)];

        for (int month = 1; month <= months; month++)
        {
            DateOnly on = thisMonth.AddMonths(month);
            low.Step(on);
            middle.Step(on);
            high.Step(on);

            if (month % 12 == 0 || month == months)
            {
                years.Add(Year(on, bornIn, low, middle, high));
            }
        }

        return new ProjectionOutcome(years, middle.Payoffs.ToList());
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
    /// The runs' figures at one point.
    /// </summary>
    private static ProjectionYear Year(DateOnly on, DateOnly bornIn, ProjectionRun low, ProjectionRun middle,
        ProjectionRun high) =>
        new(on, AgeOn(bornIn, on), low.NetWorth, middle.NetWorth, high.NetWorth, middle.WithoutHome);
}
