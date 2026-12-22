using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// The paydays a forecast looks ahead to, from the user's pay periods.
/// </summary>
public static class ForecastPaydays
{
    /// <summary>
    /// Each payday after <paramref name="today"/> up to <paramref name="until"/>, oldest first. Nothing when the
    /// periods don't follow pay.
    /// </summary>
    /// <param name="calendar">The user's pay periods.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day to look at, included.</param>
    public static IReadOnlyList<DateOnly> After(PayCalendar calendar, DateOnly today, DateOnly until)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        List<DateOnly> paydays = [];

        if (!calendar.FollowsPay)
        {
            return paydays;
        }

        DateOnly next = calendar.Containing(today).End.AddDays(1);

        while (next <= until)
        {
            paydays.Add(next);
            DateOnly after = calendar.Containing(next).End.AddDays(1);

            if (after <= next)
            {
                break;
            }

            next = after;
        }

        return paydays;
    }
}
