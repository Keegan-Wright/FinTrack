using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Calendar;
using MudBlazor;

namespace FinanceTracker.Client.Components.Calendar;

/// <summary>
/// How the user's events and debts' dates read in the calendar's day panel.
/// </summary>
public static class CalendarText
{
    /// <summary>
    /// What's saved for an event, e.g. <c>£40.00 of £100.00 saved in Birthday</c>, or what to save without a goal.
    /// Null when there's nothing to save.
    /// </summary>
    /// <param name="calendarEvent">The event.</param>
    public static string? Saving(CalendarEventItem calendarEvent)
    {
        if (calendarEvent.SavingsGoalName is { } goalName && calendarEvent.Saved is { } saved)
        {
            if (calendarEvent.SavingsTarget is { } target)
            {
                return $"{CurrencyFormatter.Format(saved)} of {CurrencyFormatter.Format(target)} saved in {goalName}";
            }

            return $"{CurrencyFormatter.Format(saved)} saved in {goalName}";
        }

        if (calendarEvent.SavingsTarget is { } toSave)
        {
            return $"Save {CurrencyFormatter.Format(toSave)} for it";
        }

        return null;
    }

    /// <summary>
    /// e.g. <c>Every year</c> or <c>Event</c>.
    /// </summary>
    /// <param name="calendarEvent">The event.</param>
    public static string Kind(CalendarEventItem calendarEvent) => calendarEvent.IsYearly ? "Every year" : "Event";

    /// <summary>
    /// What ends on the day, <c>Free trial ends</c> or <c>Contract ends</c>.
    /// </summary>
    /// <param name="end">The bill's end.</param>
    public static string BillEnd(CalendarBillEndItem end)
    {
        ArgumentNullException.ThrowIfNull(end);
        return end.Kind == CalendarBillEnd.TrialEnds ? "Free trial ends" : "Contract ends";
    }

    /// <summary>
    /// What a debt's date is, e.g. <c>Forecast to be paid off</c>, <c>Your goal to pay it off, behind</c> or
    /// <c>Mortgage deal ends</c>.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string DebtDate(CalendarDebtItem debt)
    {
        ArgumentNullException.ThrowIfNull(debt);
        if (debt.Kind == CalendarDebtDate.DealEnds)
        {
            return "Mortgage deal ends";
        }

        if (debt.Kind == CalendarDebtDate.PaidOff)
        {
            return "Forecast to be paid off";
        }

        if (debt.OnTrack == true)
        {
            return "Your goal to pay it off, on track";
        }

        return "Your goal to pay it off, behind";
    }

    /// <summary>
    /// The icon a debt's date shows with, a house for a mortgage's deal ending.
    /// </summary>
    /// <param name="debt">The debt's date.</param>
    public static string DebtIcon(CalendarDebtItem debt)
    {
        ArgumentNullException.ThrowIfNull(debt);
        if (debt.Kind == CalendarDebtDate.DealEnds)
        {
            return Icons.Material.Outlined.House;
        }

        return Icons.Material.Outlined.CreditScore;
    }

    /// <summary>
    /// The colour a debt's date shows with. A goal that's behind warns, a deal ending is something to act on, and the
    /// rest are good news.
    /// </summary>
    /// <param name="debt">The debt's date.</param>
    public static Color DebtColor(CalendarDebtItem debt)
    {
        ArgumentNullException.ThrowIfNull(debt);
        if (debt.Kind == CalendarDebtDate.DealEnds)
        {
            return Color.Info;
        }

        if (debt.OnTrack == false)
        {
            return Color.Warning;
        }

        return Color.Success;
    }

    /// <summary>
    /// e.g. <c>2 events</c>, for screen readers.
    /// </summary>
    /// <param name="count">How many events.</param>
    public static string EventsLabel(int count) => count == 1 ? "1 event" : $"{count} events";
}
