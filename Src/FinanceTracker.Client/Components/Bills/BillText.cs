using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Bills;

/// <summary>
/// How bills read on screen. How often, where from, and how each period stands.
/// </summary>
public static class BillText
{
    /// <summary>
    /// What a frequency is called, e.g. <c>Monthly</c>.
    /// </summary>
    /// <param name="frequency">How often a bill is due.</param>
    public static string FrequencyName(BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => "Weekly",
        BillFrequency.Fortnightly => "Fortnightly",
        BillFrequency.FourWeekly => "Every four weeks",
        BillFrequency.Monthly => "Monthly",
        BillFrequency.Quarterly => "Quarterly",
        BillFrequency.Yearly => "Yearly",
        _ => frequency.ToString()
    };

    /// <summary>
    /// Where a bill came from, in words.
    /// </summary>
    /// <param name="source">Where it came from.</param>
    public static string SourceName(BillSource source) => source switch
    {
        BillSource.StandingOrder => "Standing order",
        BillSource.DirectDebit => "Direct debit",
        BillSource.Detected => "Subscription",
        BillSource.Manual => "Added by you",
        _ => source.ToString()
    };

    /// <summary>
    /// e.g. <c>Current · Monthly · Direct debit</c>, with <c>· Running cost of Car</c> on a bill for an asset.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string Summary(Bill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);
        string summary = $"{bill.AccountName} · {FrequencyName(bill.Frequency)} · {SourceName(bill.Source)}";

        if (bill.AssetName is { } assetName)
        {
            return $"{summary} · Running cost of {assetName}";
        }

        return summary;
    }

    /// <summary>
    /// e.g. <c>£131.88 a year</c>, null for a yearly bill, whose amount says it already, and one that's ended.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string? YearlyCost(Bill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        if (bill.Frequency == BillFrequency.Yearly || bill.YearlyCost <= 0)
        {
            return null;
        }

        return $"{CurrencyFormatter.Format(bill.YearlyCost)} a year";
    }

    /// <summary>
    /// e.g. <c>1 price change</c> or <c>3 price changes</c>.
    /// </summary>
    /// <param name="count">How many.</param>
    public static string PriceChanges(int count) => count == 1 ? "1 price change" : $"{count} price changes";

    /// <summary>
    /// e.g. <c>£10.99 → £12.99, March 2026</c>.
    /// </summary>
    /// <param name="change">The change.</param>
    public static string PriceChange(BillPriceChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        string month = change.On.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

        return $"{CurrencyFormatter.Format(change.From)} → {CurrencyFormatter.Format(change.To)}, {month}";
    }

    /// <summary>
    /// Who said a transaction pays its bill, e.g. <c>Matched by FinTrack</c> or <c>By your rule Rent</c>, or
    /// <c>By Jane Doe's rule Rent</c> for another person's bill.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string Reason(TransactionBill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        return bill.DecidedBy switch
        {
            TransferDecidedBy.User => $"Chosen by {Who(bill.OwnerName)}",
            TransferDecidedBy.Rule => $"By {Whose(bill.OwnerName)} rule {bill.RuleName}",
            _ => "Matched by FinTrack"
        };
    }

    /// <summary>
    /// <c>you</c>, or the other person's name when it's theirs.
    /// </summary>
    /// <param name="ownerName">Whose it is when it's the other person's, null when it's the user's.</param>
    internal static string Who(string? ownerName) => ownerName ?? "you";

    /// <summary>
    /// <c>your</c>, or <c>Jane Doe's</c> when it's theirs.
    /// </summary>
    /// <param name="ownerName">Whose it is when it's the other person's, null when it's the user's.</param>
    internal static string Whose(string? ownerName)
    {
        if (ownerName is null)
        {
            return "your";
        }

        return $"{ownerName}'s";
    }

    /// <summary>
    /// How a bill reads where one is picked, telling apart bills with the same name, e.g.
    /// <c>Phone · Joint · £12.00 monthly</c>, with whose it is when someone else's, and <c>… · ended</c> once it has.
    /// </summary>
    /// <param name="bill">The bill.</param>
    public static string PickerLabel(Bill bill)
    {
        string label = $"{bill.Name} · {bill.AccountName} · {CurrencyFormatter.Format(bill.ExpectedAmount)} " +
                       FrequencyName(bill.Frequency).ToLowerInvariant();

        if (bill.SharedBy is { } sharedBy)
        {
            label = $"{label} · {sharedBy}'s";
        }

        if (bill.EndedOn is not null)
        {
            return $"{label} · ended";
        }

        return label;
    }

    /// <summary>
    /// e.g. <c>4 Nov</c>, with the year when it isn't this one.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="today">Today where the user is.</param>
    public static string Day(DateOnly day, DateOnly today)
    {
        string format = day.Year == today.Year ? "d MMM" : "d MMM yyyy";

        return day.ToString(format, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// When it's next due and when it was last paid, e.g. <c>Next due 12 Nov · Last paid £9.99 on 12 Oct</c>.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="today">Today where the user is.</param>
    public static string Dates(Bill bill, DateOnly today)
    {
        List<string> parts = [];

        if (bill.EndedOn is { } endedOn)
        {
            parts.Add($"Ended {Day(endedOn, today)}");
        }
        else if (bill.NextDue is { } nextDue)
        {
            parts.Add($"Next due {Day(nextDue, today)}");
        }

        if (bill.LastPaid is { } lastPaid && bill.LastPaidOn is { } lastPaidOn)
        {
            parts.Add($"Last paid {CurrencyFormatter.Format(lastPaid)} on {Day(lastPaidOn, today)}");
        }
        else
        {
            parts.Add("Not paid yet");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// One period on its chip, e.g. <c>Paid 12 Oct</c>, <c>Due 19 Oct</c> or <c>Late, due 3 Oct</c>.
    /// </summary>
    /// <param name="period">The bill's period.</param>
    /// <param name="today">Today where the user is.</param>
    public static string PeriodLabel(BillPeriod period, DateOnly today)
    {
        string due = Day(period.Due, today);

        return period.State switch
        {
            BillState.Paid => $"Paid {Day(period.PaidOn ?? period.Due, today)}",
            BillState.Late => $"Late, due {due}",
            BillState.Changed => $"Paid {Day(period.PaidOn ?? period.Due, today)}, price changed",
            _ => $"Due {due}"
        };
    }

    /// <summary>
    /// What changed, e.g. <c>Paid £12.99, expected £9.99</c>, null unless the period's price changed.
    /// </summary>
    /// <param name="period">The bill's period.</param>
    public static string? Changed(BillPeriod period)
    {
        if (period.State != BillState.Changed)
        {
            return null;
        }

        return $"Paid {CurrencyFormatter.Format(period.Paid)}, expected {CurrencyFormatter.Format(period.Expected)}";
    }

    /// <summary>
    /// The icon a period's state is shown with.
    /// </summary>
    /// <param name="state">How the period stands.</param>
    public static string StateIcon(BillState state) => state switch
    {
        BillState.Paid => Icons.Material.Outlined.CheckCircle,
        BillState.Late => Icons.Material.Outlined.ErrorOutline,
        BillState.Changed => Icons.Material.Outlined.PriceChange,
        _ => Icons.Material.Outlined.Schedule
    };

    /// <summary>
    /// The colour a period's state is shown in.
    /// </summary>
    /// <param name="state">How the period stands.</param>
    public static Color StateColor(BillState state) => state switch
    {
        BillState.Paid => Color.Success,
        BillState.Late => Color.Error,
        BillState.Changed => Color.Warning,
        _ => Color.Default
    };

    /// <summary>
    /// The month's total due and paid, e.g. <c>£120.00 of £340.00 paid</c>.
    /// </summary>
    /// <param name="overview">The month's bills.</param>
    public static string PaidOfDue(BillMonthOverview overview) =>
        $"{CurrencyFormatter.Format(overview.Paid)} of {CurrencyFormatter.Format(overview.Due)} paid";

    /// <summary>
    /// Whose a shared bill is and what the user can do, e.g. <c>Jane Doe's · you can change it</c>.
    /// </summary>
    /// <param name="sharedBy">Who shared it.</param>
    /// <param name="canChange">Whether the user can change it.</param>
    public static string SharedText(string sharedBy, bool canChange)
    {
        if (canChange)
        {
            return $"{sharedBy}'s · you can change it";
        }

        return $"{sharedBy}'s · you can see it";
    }
}
