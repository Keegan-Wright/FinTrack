using System.Globalization;
using FinanceTracker.Contracts.TaxYears;

namespace FinanceTracker.Client.Components.TaxYears;

/// <summary>
/// What the tax year page says.
/// </summary>
public static class TaxYearText
{
    /// <summary>
    /// e.g. <c>2026 to 2027</c>.
    /// </summary>
    /// <param name="year">The tax year.</param>
    public static string Name(TaxYearSummary year) =>
        string.Create(CultureInfo.CurrentCulture, $"{year.Start.Year} to {year.End.Year}");

    /// <summary>
    /// e.g. <c>6 Apr 2026 – 5 Apr 2027</c>, written like the year in review's dates.
    /// </summary>
    /// <param name="year">The tax year.</param>
    public static string Dates(TaxYearSummary year) => $"{Day(year.Start)} – {Day(year.End)}";

    /// <summary>
    /// How much of an allowance is used, from 0 to 1. A used up allowance is 1, as is one of 0 with anything used.
    /// </summary>
    /// <param name="used">What's used.</param>
    /// <param name="allowance">The allowance.</param>
    public static double Used(decimal used, decimal allowance)
    {
        if (allowance <= 0)
        {
            return used > 0 ? 1 : 0;
        }

        return (double)Math.Min(1m, used / allowance);
    }

    /// <summary>
    /// e.g. <c>of £20,000.00</c>.
    /// </summary>
    /// <param name="allowance">The allowance.</param>
    public static string Of(decimal allowance) => $"of {Money(allowance)}";

    /// <summary>
    /// What's left of the ISA allowance, e.g. <c>£5,000.00 left to pay in by 5 Apr 2027</c> this tax year, or
    /// <c>£5,000.00 wasn't used</c> for one that's over.
    /// </summary>
    /// <param name="year">The tax year.</param>
    public static string IsaLeft(TaxYearSummary year)
    {
        decimal left = year.IsaAllowance - year.IsaPaidIn;

        if (left < 0)
        {
            return $"{Money(-left)} over the allowance. Check with your ISA providers.";
        }

        if (left == 0)
        {
            return "The whole allowance is used.";
        }

        if (year.IsCurrent)
        {
            return $"{Money(left)} left to pay in by {Day(year.End)}.";
        }

        return $"{Money(left)} wasn't used. An ISA allowance doesn't carry over.";
    }

    /// <summary>
    /// Where the savings interest stands against the allowance, e.g. <c>£600.00 more before tax may be due</c>.
    /// </summary>
    /// <param name="year">The tax year.</param>
    public static string InterestLeft(TaxYearSummary year)
    {
        decimal left = year.SavingsAllowance - year.InterestEarned;

        if (left < 0)
        {
            return $"{Money(-left)} over your allowance, so tax may be due on it.";
        }

        if (year.IsCurrent)
        {
            return $"{Money(left)} more can be earned before tax may be due.";
        }

        return $"{Money(left)} under your allowance.";
    }

    /// <summary>
    /// Whether the interest earned is over the allowance.
    /// </summary>
    /// <param name="year">The tax year.</param>
    public static bool InterestOver(TaxYearSummary year) => year.InterestEarned > year.SavingsAllowance;

    /// <summary>
    /// An account's line under its name, e.g. <c>Joint account, your half</c>, null for none.
    /// </summary>
    /// <param name="account">The account.</param>
    public static string? AccountCaption(TaxYearAccount account)
    {
        if (account.IsJoint)
        {
            return "Joint account, your half";
        }

        return null;
    }

    /// <summary>
    /// e.g. <c>£1,000.00</c>.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static string Money(decimal amount) => amount.ToString("C", CultureInfo.CurrentCulture);

    /// <summary>
    /// e.g. <c>5 Apr 2027</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    private static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// How an ISA kept as an asset was paid into, e.g. <c>On Assets, £2,000.00 paid in elsewhere</c>.
    /// </summary>
    /// <param name="asset">The ISA.</param>
    public static string IsaAssetCaption(TaxYearIsaAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.PaidElsewhere == 0)
        {
            return "On Assets";
        }

        return $"On Assets, {Money(asset.PaidElsewhere)} paid in elsewhere";
    }
}
