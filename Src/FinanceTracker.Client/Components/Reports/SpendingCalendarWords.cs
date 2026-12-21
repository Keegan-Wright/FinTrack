using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// How the calendar heatmap words its days and the countdown to payday, and the months it shows.
/// </summary>
public static class SpendingCalendarWords
{
    /// <summary>
    /// How long until payday, e.g. "Payday in 12 days, on Friday 19 December". Null until pay is picked up.
    /// </summary>
    /// <param name="calendar">The calendar.</param>
    public static string? Countdown(SpendingCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        if (calendar.NextPayday is not { } payday)
        {
            return null;
        }

        string day = payday.ToString("dddd d MMMM", CultureInfo.CurrentCulture);
        int days = payday.DayNumber - calendar.Today.DayNumber;

        if (days == 1)
        {
            return $"Payday is tomorrow, {day}";
        }

        return $"Payday in {days} days, on {day}";
    }

    /// <summary>
    /// What a day says to a screen reader and on hover, e.g. "5 December, £23.40 over 3 payments, payday".
    /// </summary>
    /// <param name="date">The day.</param>
    /// <param name="spent">What was spent that day, null for nothing.</param>
    /// <param name="isPayday">Whether it's a payday.</param>
    public static string DayLabel(DateOnly date, SpendingDay? spent, bool isPayday)
    {
        string label = date.ToString("d MMMM", CultureInfo.CurrentCulture);

        if (spent is null)
        {
            label += ", nothing spent";
        }
        else if (spent.Payments == 1)
        {
            label += $", {CurrencyFormatter.Format(spent.Spent)} in 1 payment";
        }
        else
        {
            label += $", {CurrencyFormatter.Format(spent.Spent)} over {spent.Payments} payments";
        }

        if (isPayday)
        {
            label += ", payday";
        }

        return label;
    }

    /// <summary>
    /// The first day of each month from <see cref="SpendingCalendar.From"/> to <see cref="SpendingCalendar.To"/>,
    /// newest first.
    /// </summary>
    /// <param name="calendar">The calendar.</param>
    public static IReadOnlyList<DateOnly> Months(SpendingCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        List<DateOnly> months = [];
        DateOnly month = new(calendar.To.Year, calendar.To.Month, 1);
        DateOnly first = new(calendar.From.Year, calendar.From.Month, 1);

        while (month >= first)
        {
            months.Add(month);
            month = month.AddMonths(-1);
        }

        return months;
    }

    /// <summary>
    /// The transactions page for one day.
    /// </summary>
    /// <param name="date">The day.</param>
    public static string TransactionsLink(DateOnly date) =>
        $"Transactions{new TransactionFilterLink { From = date, To = date }.Write()}";
}
