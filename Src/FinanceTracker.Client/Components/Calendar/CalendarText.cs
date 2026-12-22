using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Calendar;

/// <summary>
/// How the user's events, debts' dates and purchases' dates read in the calendar's day panel.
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
    /// What a purchase's date is, e.g. <c>Last day to return it, bought 2 May 2026</c> or <c>Warranty ends, bought
    /// 2 May 2024</c>.
    /// </summary>
    /// <param name="purchase">The purchase's date.</param>
    public static string PurchaseDate(CalendarPurchaseItem purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        string what = purchase.Kind == CalendarPurchaseDate.ReturnBy ? "Last day to return it" : "Warranty ends";

        return $"{what}, bought {PurchaseDatesText.Day(purchase.BoughtOn)}";
    }

    /// <summary>
    /// The icon a purchase's date shows with, a return arrow for the last day to return it, a shield for a warranty.
    /// </summary>
    /// <param name="kind">Which date it is.</param>
    public static string PurchaseIcon(CalendarPurchaseDate kind)
    {
        if (kind == CalendarPurchaseDate.ReturnBy)
        {
            return Icons.Material.Outlined.AssignmentReturn;
        }

        return Icons.Material.Outlined.VerifiedUser;
    }

    /// <summary>
    /// What a day's purchase date marker says to screen readers.
    /// </summary>
    /// <param name="kind">Which date it is.</param>
    public static string PurchaseLabel(CalendarPurchaseDate kind)
    {
        if (kind == CalendarPurchaseDate.ReturnBy)
        {
            return "The last day to return something";
        }

        return "A warranty ends";
    }

    /// <summary>
    /// The transactions page on the day it was bought, searching for it.
    /// </summary>
    /// <param name="purchase">The purchase's date.</param>
    public static string PurchaseLink(CalendarPurchaseItem purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        TransactionFilterLink link = new()
        {
            From = purchase.BoughtOn, To = purchase.BoughtOn, Text = purchase.Description
        };

        return $"Transactions{link.Write()}";
    }

    /// <summary>
    /// e.g. <c>2 events</c>, for screen readers.
    /// </summary>
    /// <param name="count">How many events.</param>
    public static string EventsLabel(int count) => count == 1 ? "1 event" : $"{count} events";
}
