using System.Globalization;
using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;

namespace FinanceTracker.Client.Components.NetWorth;

/// <summary>
/// How the net worth projection reads.
/// </summary>
public static class ProjectionText
{
    /// <summary>
    /// The headline's label, e.g. <c>At 67</c>.
    /// </summary>
    /// <param name="projection">The projection.</param>
    public static string AtTarget(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        return $"At {projection.TargetAge}";
    }

    /// <summary>
    /// The band at the end, e.g. <c>£310,000 to £520,000 in 8 of 10 simulated runs</c>.
    /// </summary>
    /// <param name="projection">The projection, with points.</param>
    public static string Range(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ProjectionPoint end = projection.Points[^1];

        return $"{Money(end.Low)} to {Money(end.High)} in {projection.RangeInTen} of 10 simulated runs";
    }

    /// <summary>
    /// Where the monthly saving comes from, e.g. <c>Worked out from your last 12 months</c>.
    /// </summary>
    /// <param name="projection">The projection.</param>
    public static string SavingSource(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        if (projection.Settings.MonthlySaving is not null)
        {
            return "The figure you gave";
        }

        if (projection.WorkedOutSaving is null)
        {
            return "Nothing to work it out from yet";
        }

        if (projection.WorkedOutMonths == 1)
        {
            return "Worked out from your last month";
        }

        return $"Worked out from your last {projection.WorkedOutMonths} months";
    }

    /// <summary>
    /// Where the monthly saving comes from, and what goes into assets on top, e.g. <c>The figure you gave. £350 a
    /// month more goes into your assets</c>.
    /// </summary>
    /// <param name="projection">The projection.</param>
    public static string SavingDetail(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        string source = SavingSource(projection);

        if (projection.MonthlyIntoAssets == 0)
        {
            return source;
        }

        return $"{source}. {Money(projection.MonthlyIntoAssets)} a month more goes into your assets";
    }

    /// <summary>
    /// What the saving field says it does when left empty, e.g. <c>Left empty, £640.00 a month from your last 12
    /// months</c>.
    /// </summary>
    /// <param name="projection">The projection.</param>
    public static string SavingHelp(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        if (projection.WorkedOutSaving is not { } workedOut)
        {
            return "Money in less money out each month, transfers left out";
        }

        return $"Money in less money out. Left empty, {Money(workedOut, 2)} a month from your last " +
               $"{projection.WorkedOutMonths} months";
    }

    /// <summary>
    /// A debt paid off on the way, e.g. <c>Paid off Dec 2029, at 42</c>.
    /// </summary>
    /// <param name="payoff">The payoff.</param>
    /// <param name="bornIn">The month the user was born.</param>
    public static string PaidOff(ProjectionPayoff payoff, DateOnly bornIn)
    {
        ArgumentNullException.ThrowIfNull(payoff);

        return $"Paid off {Month(payoff.On)}, at {AgeOn(bornIn, payoff.On)}";
    }

    /// <summary>
    /// The chart's caption, saying it's an estimate and what the band is.
    /// </summary>
    /// <param name="projection">The projection.</param>
    public static string ChartCaption(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        return $"An estimate in today's money. {projection.RangeInTen} in 10 simulated runs, each with its own good " +
               "and bad years, end up in the shaded band";
    }

    /// <summary>
    /// What a goal's chance is of, e.g. <c>To have £500,000 or more, your home left out</c>.
    /// </summary>
    /// <param name="goal">The goal.</param>
    public static string GoalAim(ProjectionGoal goal)
    {
        ArgumentNullException.ThrowIfNull(goal);

        string aim = $"To have {Money(goal.Amount)} or more";

        return goal.LeavesHomeOut ? $"{aim}, your home left out" : aim;
    }

    /// <summary>
    /// What's said under a goal in the list, its chance or why it has none.
    /// </summary>
    /// <param name="projection">The projection.</param>
    /// <param name="goal">Its goal.</param>
    public static string GoalOutcome(NetWorthProjection projection, ProjectionGoal goal)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(goal);

        string home = goal.LeavesHomeOut ? "Your home left out" : "Everything counted";

        if (projection.GoalInTen is { } inTen)
        {
            return $"{home}. {ProjectionOdds.Text(inTen)}";
        }

        return projection.LeftOut(goal.Age) ?? home;
    }

    /// <summary>
    /// What happens to a withdrawal, e.g. <c>Spent from investments</c>, or why it's left out.
    /// </summary>
    /// <param name="projection">The projection.</param>
    /// <param name="withdrawal">The withdrawal.</param>
    public static string WithdrawalOutcome(NetWorthProjection projection, ProjectionWithdrawal withdrawal)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(withdrawal);

        if (projection.LeftOut(withdrawal.Age) is { } leftOut)
        {
            return leftOut;
        }

        string from = RateLabel(withdrawal.TakenFrom).ToLower(CultureInfo.CurrentCulture);

        return withdrawal.IsKeptAsCash ? $"Moved from {from} to cash" : $"Spent from {from}";
    }

    /// <summary>
    /// What the what if changes, e.g. <c>£200.00 more a month, 2 years later</c>, null when it's none.
    /// </summary>
    /// <param name="extraMonthlySaving">Saved a month on top, negative for less.</param>
    /// <param name="yearsLater">Years added to the target age, negative for earlier.</param>
    public static string? WhatIf(decimal extraMonthlySaving, int yearsLater)
    {
        List<string> parts = [];

        if (extraMonthlySaving > 0)
        {
            parts.Add($"{Money(extraMonthlySaving, 2)} more a month");
        }
        else if (extraMonthlySaving < 0)
        {
            parts.Add($"{Money(-extraMonthlySaving, 2)} less a month");
        }

        if (yearsLater != 0)
        {
            parts.Add(Years(yearsLater));
        }

        if (parts.Count == 0)
        {
            return null;
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// A kind of asset's growth field's label, e.g. <c>Pension</c>, with Cash saying it covers accounts too.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string RateLabel(AssetKind kind)
    {
        if (kind == AssetKind.Cash)
        {
            return "Cash and accounts";
        }

        return AssetText.KindName(kind);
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
    /// The user's age with the months since their birthday as part of a year, e.g. 36.5.
    /// </summary>
    /// <param name="bornIn">The first day of the month they were born.</param>
    /// <param name="on">The day.</param>
    public static decimal ExactAgeOn(DateOnly bornIn, DateOnly on) =>
        ((on.Year - bornIn.Year) * 12 + on.Month - bornIn.Month) / 12m;

    /// <summary>
    /// The month, e.g. <c>Dec 2029</c>.
    /// </summary>
    /// <param name="month">Any day in the month.</param>
    public static string Month(DateOnly month) => month.ToString("MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// e.g. <c>£310,000</c>, without pence.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="decimals">How many decimal places, none to start with.</param>
    public static string Money(decimal amount, int decimals = 0) =>
        amount.ToString($"C{decimals}", CultureInfo.CurrentCulture);

    /// <summary>
    /// e.g. <c>2 years later</c> or <c>1 year earlier</c>.
    /// </summary>
    /// <param name="yearsLater">Years later, negative for earlier.</param>
    private static string Years(int yearsLater)
    {
        int years = Math.Abs(yearsLater);
        string unit = years == 1 ? "year" : "years";
        string way = yearsLater > 0 ? "later" : "earlier";

        return $"{years} {unit} {way}";
    }
}
