using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.Forecasting;
using MudBlazor;

namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// How what if changes and their results read.
/// </summary>
public static class WhatIfText
{
    /// <summary>
    /// Every kind of change, in the order they're offered.
    /// </summary>
    public static IReadOnlyList<ScenarioChangeKind> Kinds { get; } =
    [
        ScenarioChangeKind.CancelBill,
        ScenarioChangeKind.NewBill,
        ScenarioChangeKind.ChangePay,
        ScenarioChangeKind.MoreToGoal,
        ScenarioChangeKind.MoreToDebt,
        ScenarioChangeKind.TakeLoan,
        ScenarioChangeKind.OneOffSpend
    ];

    /// <summary>
    /// What a kind of change is called where it's chosen, e.g. <c>Cancel a bill</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindName(ScenarioChangeKind kind) => kind switch
    {
        ScenarioChangeKind.CancelBill => "Cancel a bill",
        ScenarioChangeKind.ChangePay => "Change my pay",
        ScenarioChangeKind.MoreToGoal => "Put more towards a savings goal",
        ScenarioChangeKind.MoreToDebt => "Pay more off a debt",
        ScenarioChangeKind.OneOffSpend => "A one-off spend",
        ScenarioChangeKind.NewBill => "A new bill",
        ScenarioChangeKind.TakeLoan => "Take out a loan",
        _ => kind.ToString()
    };

    /// <summary>
    /// The icon a change is shown with.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string Icon(ScenarioChangeKind kind) => kind switch
    {
        ScenarioChangeKind.CancelBill => Icons.Material.Outlined.EventBusy,
        ScenarioChangeKind.ChangePay => Icons.Material.Outlined.Payments,
        ScenarioChangeKind.MoreToGoal => Icons.Material.Outlined.Savings,
        ScenarioChangeKind.MoreToDebt => Icons.Material.Outlined.CreditScore,
        ScenarioChangeKind.OneOffSpend => Icons.Material.Outlined.ShoppingBag,
        ScenarioChangeKind.NewBill => Icons.Material.Outlined.EventRepeat,
        ScenarioChangeKind.TakeLoan => Icons.Material.Outlined.AccountBalance,
        _ => Icons.Material.Outlined.Circle
    };

    /// <summary>
    /// What a change does, e.g. <c>Cancel Phone</c>, <c>Pay of £2,100.00 from Thu 1 Jan</c>, <c>£50.00 more a month
    /// to Holiday</c>, <c>£100.00 more a month off Car loan</c>, <c>New sofa, £800.00 on Fri 12 Dec</c>, <c>Gym,
    /// £30.00 monthly from Fri 1 Jan</c> or <c>Car, £20,000.00 to the seller on Fri 1 Jan with £1,000.00 down, then
    /// £300.00 a month for 36 months</c>.
    /// </summary>
    /// <param name="change">The change.</param>
    public static string Describe(ScenarioChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        string amount = CurrencyFormatter.Format(change.Amount);
        string on = change.On is { } day ? ForecastText.Day(day) : string.Empty;

        return change.Kind switch
        {
            ScenarioChangeKind.CancelBill => $"Cancel {change.Name ?? "a bill"}",
            ScenarioChangeKind.ChangePay => $"Pay of {amount} from {on}",
            ScenarioChangeKind.MoreToGoal => $"{amount} more a month to {change.Name ?? "a savings goal"}",
            ScenarioChangeKind.MoreToDebt => $"{amount} more a month off {change.Name ?? "a debt"}",
            ScenarioChangeKind.OneOffSpend => $"{change.Name ?? "One-off spend"}, {amount} on {on}",
            ScenarioChangeKind.NewBill => NewBill(change, amount, on),
            ScenarioChangeKind.TakeLoan => Loan(change, amount, on),
            _ => change.Kind.ToString()
        };
    }

    /// <summary>
    /// e.g. <c>Gym, £30.00 monthly from Fri 1 Jan</c>.
    /// </summary>
    /// <param name="change">The new bill.</param>
    /// <param name="amount">Each payment, formatted.</param>
    /// <param name="on">Its first payment, formatted.</param>
    private static string NewBill(ScenarioChange change, string amount, string on)
    {
        string often = change.Frequency is { } frequency
            ? BillText.FrequencyName(frequency).ToLower(CultureInfo.CurrentCulture)
            : "regularly";

        return $"{change.Name ?? "New bill"}, {amount} {often} from {on}";
    }

    /// <summary>
    /// e.g. <c>Car, £20,000.00 to the seller on Fri 1 Jan with £1,000.00 down, then £300.00 a month for 36 months</c>
    /// or <c>Loan, £5,000.00 into your account on Fri 1 Jan, then £250.00 a month for 24 months</c>.
    /// </summary>
    /// <param name="change">The loan.</param>
    /// <param name="amount">What's borrowed, formatted.</param>
    /// <param name="on">When it arrives, formatted.</param>
    private static string Loan(ScenarioChange change, string amount, string on)
    {
        string repayment = CurrencyFormatter.Format(change.Repayment ?? 0);
        int months = change.Months ?? 0;
        string unit = months == 1 ? "month" : "months";
        string where = change.ArrivesInAccount == true ? "into your account" : "to the seller";
        string deposit = change.Deposit is > 0 ? $" with {CurrencyFormatter.Format(change.Deposit.Value)} down" : "";

        return $"{change.Name ?? "Loan"}, {amount} {where} on {on}{deposit}, " +
               $"then {repayment} a month for {months} {unit}";
    }

    /// <summary>
    /// Why a change whose bill, goal or debt has gone changes nothing.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string Gone(ScenarioChangeKind kind) => kind switch
    {
        ScenarioChangeKind.CancelBill => "This bill has gone, so it changes nothing",
        ScenarioChangeKind.MoreToGoal => "This goal has gone, so it changes nothing",
        ScenarioChangeKind.MoreToDebt => "This debt has gone, so it changes nothing",
        _ => "This changes nothing"
    };

    /// <summary>
    /// A month a goal is reached or a debt paid off, e.g. <c>Mar 2027</c>, or <paramref name="none"/> without one.
    /// </summary>
    /// <param name="day">The day, null for none.</param>
    /// <param name="none">What to say without one.</param>
    public static string Month(DateOnly? day, string none)
    {
        if (day is not { } month)
        {
            return none;
        }

        return month.ToString("MMM yyyy", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// How much sooner or later a goal or debt finishes, e.g. <c>3 months sooner</c>, null when it's the same month or
    /// either never finishes.
    /// </summary>
    /// <param name="before">When it finishes as it is.</param>
    /// <param name="after">When it finishes with the changes.</param>
    public static string? Sooner(DateOnly? before, DateOnly? after)
    {
        if (before is not { } from || after is not { } to)
        {
            return null;
        }

        int months = (from.Year - to.Year) * 12 + from.Month - to.Month;

        if (months == 0)
        {
            return null;
        }

        int count = Math.Abs(months);
        string unit = count == 1 ? "month" : "months";
        string way = months > 0 ? "sooner" : "later";

        return $"{count} {unit} {way}";
    }
}
