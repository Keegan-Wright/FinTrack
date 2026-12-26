using System.ComponentModel;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// Tools for where the user's net worth could get to.
/// </summary>
/// <param name="netWorthService">Projects the net worth, the same as the Looking ahead tab.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class NetWorthProjectionTools(INetWorthService netWorthService, PageLinks pageLinks)
{
    /// <summary>
    /// How many years apart the ages in a result are.
    /// </summary>
    private const int YearsApart = 5;

    /// <summary>
    /// Goes with a result for a user who hasn't said when they were born.
    /// </summary>
    private const string NeedsBornIn =
        "The month the user was born isn't set, so there's no projection. Say to set it up on the Looking ahead tab.";

    /// <summary>
    /// Goes with a result for a user at or past the age it looks ahead to.
    /// </summary>
    private const string PastTargetAge =
        "The user is already the age it looks ahead to or older. Say to choose a later age on the Looking ahead tab.";

    /// <summary>
    /// The user's net worth carried forward to the age they chose, with an unsaved what if.
    /// </summary>
    /// <param name="extraMonthlySaving">More saved a month, below 0 for less.</param>
    /// <param name="yearsLater">Years later to look ahead to, below 0 for earlier.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_net_worth_projection")]
    [Description("Projects the user's net worth to the age they chose, in today's money, with a range. Can try " +
        "saving more or less a month, or a later or earlier age.")]
    public async Task<object> GetNetWorthProjectionAsync(
        [Description("More a month, below 0 for less.")] decimal? extraMonthlySaving = null,
        [Description("Years later, below 0 for earlier.")] int? yearsLater = null,
        CancellationToken cancellationToken = default)
    {
        ProjectionWhatIf whatIf = new()
        {
            ExtraMonthlySaving = extraMonthlySaving ?? 0,
            YearsLater = yearsLater ?? 0
        };

        if (!whatIf.IsWithinLimits)
        {
            return new ToolRefusal($"Keep extraMonthlySaving within {ProjectionWhatIf.MostExtraSaving:0} either way " +
                $"and yearsLater within {ProjectionWhatIf.MostYears}.");
        }

        NetWorthProjection projection = await netWorthService.GetProjectionAsync(whatIf, cancellationToken);
        string link = pageLinks.For(ToolLinks.NetWorthAhead);
        string savingFrom = SavingFrom(projection);

        if (projection.NeedsBornIn || projection.IsPastTargetAge || projection.Points.Count == 0)
        {
            string note = projection.NeedsBornIn ? NeedsBornIn : PastTargetAge;

            return new NetWorthProjectionSummary(note, projection.TargetAge, null, null, projection.MonthlySaving,
                savingFrom, [], [], link);
        }

        ProjectionPoint end = projection.Points[^1];
        DateOnly bornIn = projection.Settings.BornIn!.Value;

        List<ProjectedPayoff> paidOff = projection.Payoffs
            .Select(x => new ProjectedPayoff(x.Name, x.On, AgeOn(bornIn, x.On)))
            .ToList();

        decimal? withoutHome = projection.HasHome ? end.WithoutHome : null;

        return new NetWorthProjectionSummary(Estimate(projection), projection.TargetAge, Aged(end), withoutHome,
            projection.MonthlySaving, savingFrom, EveryFewYears([.. projection.Points]), paidOff, link)
        {
            MonthlyIntoAssets = projection.MonthlyIntoAssets,
            Breakdown = projection.Breakdown,
            Goal = GoalOf(projection),
            Withdrawals = WithdrawalsOf(projection)
        };
    }

    /// <summary>
    /// Where the saving a month comes from.
    /// </summary>
    /// <param name="projection">The projection.</param>
    private static string SavingFrom(NetWorthProjection projection)
    {
        if (projection.Settings.MonthlySaving is not null)
        {
            return "The figure the user gave.";
        }

        if (projection.WorkedOutSaving is null)
        {
            return "Nothing to work it out from yet, so none.";
        }

        return $"Worked out from the last {projection.WorkedOutMonths} months' money in less money out.";
    }

    /// <summary>
    /// Goes with a projection, so it isn't given as a forecast.
    /// </summary>
    /// <param name="projection">The projection.</param>
    private static string Estimate(NetWorthProjection projection) =>
        $"An estimate in today's money, not a prediction. {projection.RangeInTen} in 10 simulated runs end up " +
        "between low and high. It leaves out tax and pension rules.";

    /// <summary>
    /// The user's goal with its chance, null without one.
    /// </summary>
    /// <param name="projection">The projection.</param>
    private static ProjectedGoal? GoalOf(NetWorthProjection projection)
    {
        if (projection.Settings.Goal is not { } goal)
        {
            return null;
        }

        string chance = projection.GoalInTen is { } inTen
            ? ProjectionOdds.Text(inTen)
            : projection.LeftOut(goal.Age) ?? "Not known";

        return new ProjectedGoal(goal.Amount, goal.Age, goal.LeavesHomeOut, chance);
    }

    /// <summary>
    /// The withdrawals the figures count, null without any.
    /// </summary>
    /// <param name="projection">The projection.</param>
    private static List<ProjectedWithdrawal>? WithdrawalsOf(NetWorthProjection projection)
    {
        List<ProjectedWithdrawal> withdrawals = projection.Settings.Withdrawals
            .Where(x => projection.LeftOut(x.Age) is null)
            .Select(static x => new ProjectedWithdrawal(x.Name, x.Amount, x.Age, x.IsKeptAsCash))
            .ToList();

        return withdrawals.Count == 0 ? null : withdrawals;
    }

    /// <summary>
    /// The first point, every few years after and the last.
    /// </summary>
    /// <param name="points">The projection, a point a year and the end.</param>
    private static List<ProjectedAge> EveryFewYears(List<ProjectionPoint> points)
    {
        int first = points[0].Age;

        List<ProjectedAge> ages = points
            .Where(x => (x.Age - first) % YearsApart == 0)
            .DistinctBy(static x => x.Age)
            .Select(Aged)
            .ToList();

        if (ages[^1].Age != points[^1].Age)
        {
            ages.Add(Aged(points[^1]));
        }

        return ages;
    }

    /// <summary>
    /// A point as an age.
    /// </summary>
    /// <param name="point">The point.</param>
    private static ProjectedAge Aged(ProjectionPoint point) =>
        new(point.Age, point.Low, point.Middle, point.High);

    /// <summary>
    /// The user's age in a month.
    /// </summary>
    /// <param name="bornIn">The month they were born.</param>
    /// <param name="on">The month.</param>
    private static int AgeOn(DateOnly bornIn, DateOnly on)
    {
        int age = on.Year - bornIn.Year;

        if (on.Month < bornIn.Month)
        {
            age--;
        }

        return age;
    }
}
