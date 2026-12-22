using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Calendar;

namespace FinanceTracker.Domain.YearlyCosts;

/// <summary>
/// Works out the costs that come round less often than monthly, from bills paid quarterly or yearly and yearly
/// calendar events with an amount, and what to put aside for each.
/// </summary>
public static class YearlyCostCalculator
{
    /// <summary>
    /// Each running quarterly or yearly bill and each yearly event with an amount, soonest first.
    /// </summary>
    /// <param name="bills">The bills the user sees.</param>
    /// <param name="events">The calendar events the user sees.</param>
    /// <param name="saved">What each savings goal has saved, by id.</param>
    /// <param name="today">Today where the user is.</param>
    public static IReadOnlyList<YearlyCost> From(IEnumerable<Bill> bills, IEnumerable<CalendarEvent> events,
        IReadOnlyDictionary<Guid, decimal> saved, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(bills);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(saved);

        List<YearlyCost> costs = [];

        foreach (Bill bill in bills)
        {
            if (bill.Frequency is not (BillFrequency.Quarterly or BillFrequency.Yearly) ||
                bill.NextDue(today) is not { } next)
            {
                continue;
            }

            costs.Add(Cost(YearlyCostSource.Bill, bill.Id, bill.Name, bill.ExpectedOn(next), next,
                BillCalculator.TimesAYear(bill.Frequency), bill.SavingsGoalId, saved, today));
        }

        foreach (CalendarEvent calendarEvent in events)
        {
            if (calendarEvent.Recurrence != EventRecurrence.Yearly ||

                calendarEvent.SavingsTarget is not > 0 ||
                calendarEvent.NextOn(today) is not { } next)
            {
                continue;
            }

            costs.Add(Cost(YearlyCostSource.Event, calendarEvent.Id, calendarEvent.Title,
                calendarEvent.SavingsTarget.Value, next, 1, calendarEvent.SavingsGoalId, saved, today));
        }

        return [.. costs.OrderBy(static x => x.NextOn).ThenBy(static x => x.Name, StringComparer.CurrentCulture)];
    }

    /// <summary>
    /// What to put aside each month to have <paramref name="amount"/> by <paramref name="nextOn"/>. That's what's
    /// still needed, the amount less what's saved, over the months left, so a late start asks more each month.
    /// </summary>
    /// <param name="amount">What it costs.</param>
    /// <param name="saved">What's saved for it so far.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="nextOn">When it's due.</param>
    public static decimal SetAside(decimal amount, decimal saved, DateOnly today, DateOnly nextOn)
    {
        decimal needed = Math.Max(0, amount - saved);

        return Math.Round(needed / MonthsLeft(today, nextOn), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Whole months from <paramref name="today"/> to <paramref name="nextOn"/>, at least 1, so one due this month
    /// asks for all that's needed.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    /// <param name="nextOn">When it's due.</param>
    public static int MonthsLeft(DateOnly today, DateOnly nextOn)
    {
        int months = (nextOn.Year - today.Year) * 12 + nextOn.Month - today.Month;

        if (nextOn.Day < today.Day)
        {
            months--;
        }

        return Math.Max(1, months);
    }

    /// <summary>
    /// One cost, with what its goal has saved and what to put aside for it.
    /// </summary>
    private static YearlyCost Cost(YearlyCostSource source, Guid sourceId, string name, decimal amount,
        DateOnly nextOn, int timesAYear, Guid? goalId, IReadOnlyDictionary<Guid, decimal> saved, DateOnly today)
    {
        decimal goalSaved = 0;

        if (goalId is { } id && saved.TryGetValue(id, out decimal found))
        {
            goalSaved = found;
        }

        return new YearlyCost(source, sourceId, name, amount, nextOn, timesAYear, goalId, goalSaved,
            SetAside(amount, goalSaved, today, nextOn));
    }
}
