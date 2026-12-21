using System.Globalization;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Contracts.Reports.Inflation;

/// <summary>
/// What the inflation report says, the same on the page, in the PDF and in the year in review.
/// </summary>
public static class InflationWording
{
    /// <summary>
    /// The fewest visits to a place in each period for its average to count.
    /// </summary>
    public const int FewestVisits = 6;

    /// <summary>
    /// Says the report is what the user pays, not a price index.
    /// </summary>
    public const string About = "This is what you pay, not a price index.";

    /// <summary>
    /// How bills are compared.
    /// </summary>
    public const string BillsCaption =
        "The price of each payment, or the average payment where it varies with use. Bills paid in only one period " +
        "aren't in the figure.";

    /// <summary>
    /// How places are compared.
    /// </summary>
    public const string PlacesCaption =
        "The average a visit, which also rises when you buy more. Payments for your bills aren't counted.";

    /// <summary>
    /// How tags are compared.
    /// </summary>
    public const string TagsCaption = "All you spent on each, so spending more often counts as a rise.";

    /// <summary>
    /// Said when no bill was paid in both periods.
    /// </summary>
    public const string NoBills = "No bills were paid in both periods.";

    /// <summary>
    /// Said when no place was visited often enough.
    /// </summary>
    public static string NoPlaces =>
        $"Nowhere had at least {FewestVisits} visits in both periods.";

    /// <summary>
    /// Said when no tag was spent on in both periods.
    /// </summary>
    public const string NoTags = "No tags were spent on in both periods.";

    /// <summary>
    /// e.g. <c>Up 4.2%</c>, <c>Down 1%</c> or <c>No change</c>.
    /// </summary>
    /// <param name="figure">What it cost and costs.</param>
    public static string Change(InflationFigure figure)
    {
        ArgumentNullException.ThrowIfNull(figure);

        if (figure.ChangePercent is not { } percent || percent == 0)
        {
            return "No change";
        }

        string amount = Math.Abs(percent).ToString("0.#", CultureInfo.CurrentCulture);

        if (percent > 0)
        {
            return $"Up {amount}%";
        }

        return $"Down {amount}%";
    }

    /// <summary>
    /// e.g. <c>£10.99 to £12.99 a month</c>, or <c>About £92.00 to £104.00 a month, varies with use</c>.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string Prices(InflationBill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        string often = Often(bill.Frequency);

        if (bill.VariesWithUse)
        {
            return $"About {Money(bill.Before)} to {Money(bill.Now)} {often}, varies with use";
        }

        if (bill.Change == 0)
        {
            return $"{Money(bill.Now)} {often}";
        }

        return $"{Money(bill.Before)} to {Money(bill.Now)} {often}";
    }

    /// <summary>
    /// e.g. <c>£10.99 a month</c>.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string Price(InflationOtherBill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        return $"{Money(bill.Amount)} {Often(bill.Frequency)}";
    }

    /// <summary>
    /// e.g. <c>£6.10 to £6.80 a visit, 48 visits against 52</c>.
    /// </summary>
    /// <param name="place">The place.</param>
    public static string Prices(InflationPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);

        string visits = place.Visits.ToString("n0", CultureInfo.CurrentCulture);
        string visitsBefore = place.VisitsBefore.ToString("n0", CultureInfo.CurrentCulture);

        return $"{Amounts(place)} a visit, {visits} visits against {visitsBefore}";
    }

    /// <summary>
    /// e.g. <c>£1,204.00 to £1,255.00</c>.
    /// </summary>
    /// <param name="figure">What it cost and costs.</param>
    public static string Amounts(InflationFigure figure)
    {
        ArgumentNullException.ThrowIfNull(figure);

        return $"{Money(figure.Before)} to {Money(figure.Now)}";
    }

    /// <summary>
    /// The dates compared, e.g. <c>1 Dec 2025 – 30 Nov 2026 against 1 Dec 2024 – 30 Nov 2025</c>. Only the dates
    /// looked at when there's nothing to compare with.
    /// </summary>
    /// <param name="report">The report.</param>
    public static string Dates(InflationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        string dates = Range(report.From, report.To);

        if (report is not { EarlierFrom: { } from, EarlierTo: { } to })
        {
            return dates;
        }

        return $"{dates} against {Range(from, to)}";
    }

    /// <summary>
    /// Says fewer than 12 months are compared, and why. Null when it's 12 or the user chose the dates.
    /// </summary>
    /// <param name="report">The report.</param>
    public static string? Shortened(InflationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (report is not { CanCompare: true, MonthsCompared: < 12 and var months, HistoryFrom: { } first })
        {
            return null;
        }

        string compared = months == 1 ? "last full month" : $"last {months} full months";

        return $"Your transactions start on {Day(first)}, so only your {compared} can be compared with a year earlier.";
    }

    /// <summary>
    /// Says there's nothing to compare with yet, and from when there are transactions.
    /// </summary>
    /// <param name="report">The report.</param>
    public static string NotEnoughHistory(InflationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (report.HistoryFrom is not { } first)
        {
            return "No transactions match these filters.";
        }

        if (report.MonthsCompared is not null)
        {
            return $"Your transactions start on {Day(first)}. Comparing needs a full month and the same month a year " +
                   "earlier.";
        }

        return $"Your transactions start on {Day(first)}. Comparing {Range(report.From, report.To)} needs the same " +
               "dates a year earlier.";
    }

    /// <summary>
    /// The line in the year in review, e.g. <c>Your bills cost 4.2% more than a year earlier, and a visit to your
    /// usual places 1% less</c>. Null without either figure.
    /// </summary>
    /// <param name="inflation">The year's figures, null when there's no year to compare with.</param>
    public static string? InReview(ReviewInflation? inflation)
    {
        if (inflation?.BillsPercent is { } bills)
        {
            string line = $"Your bills cost {AgainstAYearEarlier(bills)}";

            if (inflation.PlacesPercent is { } alsoPlaces)
            {
                line += $", and a visit to your usual places {MoreOrLess(alsoPlaces)}";
            }

            return line;
        }

        if (inflation?.PlacesPercent is { } places)
        {
            return $"A visit to your usual places cost {AgainstAYearEarlier(places)}";
        }

        return null;
    }

    /// <summary>
    /// e.g. <c>4.2% more than a year earlier</c> or <c>the same as a year earlier</c>.
    /// </summary>
    /// <param name="percent">The change.</param>
    private static string AgainstAYearEarlier(decimal percent)
    {
        if (percent == 0)
        {
            return "the same as a year earlier";
        }

        return $"{MoreOrLess(percent)} than a year earlier";
    }

    /// <summary>
    /// e.g. <c>4.2% more</c>, <c>1% less</c> or <c>the same</c>.
    /// </summary>
    /// <param name="percent">The change.</param>
    private static string MoreOrLess(decimal percent)
    {
        if (percent == 0)
        {
            return "the same";
        }

        string amount = Math.Abs(percent).ToString("0.#", CultureInfo.CurrentCulture);

        if (percent > 0)
        {
            return $"{amount}% more";
        }

        return $"{amount}% less";
    }

    /// <summary>
    /// How often a payment is made, e.g. <c>a month</c>.
    /// </summary>
    /// <param name="frequency">How often.</param>
    private static string Often(BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => "a week",
        BillFrequency.Fortnightly => "a fortnight",
        BillFrequency.FourWeekly => "every four weeks",
        BillFrequency.Quarterly => "a quarter",
        BillFrequency.Yearly => "a year",
        _ => "a month"
    };

    /// <summary>
    /// e.g. <c>1 Dec 2025 – 30 Nov 2026</c>.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static string Range(DateOnly from, DateOnly to) => $"{Day(from)} – {Day(to)}";

    /// <summary>
    /// e.g. <c>1 Dec 2025</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    private static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// The amount as the user's culture writes it.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static string Money(decimal amount) => ReviewWording.Money(amount);
}
