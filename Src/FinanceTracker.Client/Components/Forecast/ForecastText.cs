using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Forecasting;
using MudBlazor;

namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// How the forecast's days and lines read.
/// </summary>
public static class ForecastText
{
    /// <summary>
    /// A day, e.g. <c>Thu 25 Dec</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("ddd d MMM", CultureInfo.CurrentCulture);

    /// <summary>
    /// What safe to spend runs until, e.g. <c>until payday on Thu 25 Dec</c> or <c>until the end of December</c>.
    /// </summary>
    /// <param name="nextPayday">The next payday, null without pay to go by.</param>
    /// <param name="spendUntil">The last day it covers.</param>
    public static string Until(DateOnly? nextPayday, DateOnly spendUntil)
    {
        if (nextPayday is { } payday)
        {
            return $"until payday on {Day(payday)}";
        }

        return $"until the end of {spendUntil.ToString("MMMM", CultureInfo.CurrentCulture)}";
    }

    /// <summary>
    /// The warning when the forecast goes below nothing, e.g. <c>Your spending accounts are forecast to go below £0.00
    /// on Mon 21 Dec, before payday on Thu 31 Dec.</c>
    /// </summary>
    /// <param name="belowOn">The first day it's below.</param>
    /// <param name="nextPayday">The next payday, null without pay to go by.</param>
    /// <param name="spendUntil">The last day safe to spend covers.</param>
    public static string BelowZero(DateOnly belowOn, DateOnly? nextPayday, DateOnly spendUntil)
    {
        string before = $"before the end of {spendUntil.ToString("MMMM", CultureInfo.CurrentCulture)}";

        if (nextPayday is { } payday)
        {
            before = $"before payday on {Day(payday)}";
        }

        return $"Your spending accounts are forecast to go below {CurrencyFormatter.Format(0)} on {Day(belowOn)}, " +
               $"{before}.";
    }

    /// <summary>
    /// Where a line comes from, e.g. <c>Direct debit</c>.
    /// </summary>
    /// <param name="kind">Where it comes from.</param>
    public static string Kind(ForecastItemKind kind) => kind switch
    {
        ForecastItemKind.Pay => "Pay",
        ForecastItemKind.Bill => "Bill",
        ForecastItemKind.StandingOrder => "Standing order",
        ForecastItemKind.DirectDebit => "Direct debit",
        ForecastItemKind.Budget => "Budget",
        ForecastItemKind.PaydaySplit => "Payday allocation",
        ForecastItemKind.WhatIf => "What if",
        _ => kind.ToString()
    };

    /// <summary>
    /// The icon a line is shown with.
    /// </summary>
    /// <param name="kind">Where it comes from.</param>
    public static string Icon(ForecastItemKind kind) => kind switch
    {
        ForecastItemKind.Pay => Icons.Material.Outlined.Payments,
        ForecastItemKind.Bill => Icons.Material.Outlined.EventRepeat,
        ForecastItemKind.StandingOrder => Icons.Material.Outlined.Repeat,
        ForecastItemKind.DirectDebit => Icons.Material.Outlined.Repeat,
        ForecastItemKind.Budget => Icons.Material.Outlined.AccountBalanceWallet,
        ForecastItemKind.PaydaySplit => Icons.Material.Outlined.CallSplit,
        ForecastItemKind.WhatIf => Icons.Material.Outlined.Science,
        _ => Icons.Material.Outlined.Circle
    };

    /// <summary>
    /// A line's detail, its kind and the accounts it's in or moved between, e.g. <c>Bill · Joint account</c> or
    /// <c>Payday allocation · Current account to Savings</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string Detail(ForecastLine line)
    {
        string kind = Kind(line.Kind);

        if (line.From is not null && line.To is not null)
        {
            return $"{kind} · {line.From} to {line.To}";
        }

        if (line.To is not null)
        {
            return $"{kind} · to {line.To}";
        }

        if (line.From is not null)
        {
            return $"{kind} · {line.From}";
        }

        return kind;
    }
}
