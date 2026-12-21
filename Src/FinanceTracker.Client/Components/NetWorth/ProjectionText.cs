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
    /// The band at the end, e.g. <c>£310,000 to £520,000 with growth 2 points either way</c>.
    /// </summary>
    /// <param name="projection">The projection, with points.</param>
    public static string Range(NetWorthProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ProjectionPoint end = projection.Points[^1];
        string points = projection.BandPoints.ToString("0.##", CultureInfo.CurrentCulture);

        return $"{Money(end.Low)} to {Money(end.High)} with growth {points} points either way";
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
        string points = projection.BandPoints.ToString("0.##", CultureInfo.CurrentCulture);

        return $"An estimate in today's money. The shaded band is growth {points} points lower and higher";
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
