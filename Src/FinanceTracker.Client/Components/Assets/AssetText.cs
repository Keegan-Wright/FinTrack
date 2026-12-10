using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Assets;

/// <summary>
/// How assets read on the net worth and asset pages.
/// </summary>
public static class AssetText
{
    /// <summary>
    /// The kinds in the order the picker lists them.
    /// </summary>
    public static IReadOnlyList<AssetKind> Kinds { get; } =
    [
        AssetKind.Property, AssetKind.Pension, AssetKind.Investments, AssetKind.Vehicle, AssetKind.Cash,
        AssetKind.Other
    ];

    /// <summary>
    /// The kind as the user reads it, e.g. <c>Property</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindName(AssetKind kind) => kind switch
    {
        AssetKind.Property => "Property",
        AssetKind.Pension => "Pension",
        AssetKind.Investments => "Investments",
        AssetKind.Vehicle => "Vehicle",
        AssetKind.Cash => "Cash",
        _ => "Other"
    };

    /// <summary>
    /// The icon the kind is shown with.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindIcon(AssetKind kind) => kind switch
    {
        AssetKind.Property => Icons.Material.Outlined.Home,
        AssetKind.Pension => Icons.Material.Outlined.Savings,
        AssetKind.Investments => Icons.Material.Outlined.ShowChart,
        AssetKind.Vehicle => Icons.Material.Outlined.DirectionsCar,
        AssetKind.Cash => Icons.Material.Outlined.Payments,
        _ => Icons.Material.Outlined.Category
    };

    /// <summary>
    /// What it is and when it was valued, e.g. <c>Property · valued 3 Oct 2026</c> or <c>Cash ISA · valued 3 Oct
    /// 2026</c>.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string Summary(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        string kind = KindName(asset.Kind);
        if (asset.IsIsa)
        {
            kind = $"{kind} ISA";
        }

        return $"{kind} · valued {Day(asset.ValuedOn)}";
    }

    /// <summary>
    /// When the user is reminded to update its value, e.g. <c>You're reminded every 3 months</c>.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string Reminder(Asset asset)
    {
        if (asset.RemindEveryMonths is not { } months)
        {
            return "No reminder to update it";
        }

        if (asset.IsUpdateDue)
        {
            return "Due a new value";
        }

        string every = months == 1 ? "every month" : $"every {months} months";
        return $"Reminded {every}, next on {Day(asset.UpdateDueOn!.Value)}";
    }

    /// <summary>
    /// How its value moved from the one before, e.g. <c>+£2,000.00 since 3 Jul 2026</c>, null for the first.
    /// </summary>
    /// <param name="values">Its values, oldest first.</param>
    /// <param name="index">Which value.</param>
    public static string? ChangeFromBefore(IReadOnlyList<AssetValue> values, int index)
    {
        if (index <= 0 || index >= values.Count)
        {
            return null;
        }

        decimal change = values[index].Value - values[index - 1].Value;
        string sign = change > 0 ? "+" : "";
        return $"{sign}{change.ToString("C", CultureInfo.CurrentCulture)} since {Day(values[index - 1].On)}";
    }

    /// <summary>
    /// Whose it is and what the user can do with it, e.g. <c>Jane Doe's · you can change it</c>, null for their own.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string? Shared(Asset asset)
    {
        if (asset.SharedBy is not { } sharedBy)
        {
            return null;
        }

        if (asset.CanChange)
        {
            return $"{sharedBy}'s · you can change it";
        }

        return $"{sharedBy}'s · you can see it";
    }

    /// <summary>
    /// When its worth is from, e.g. <c>Valued 3 Oct 2026</c>, or <c>Valued 3 Oct 2026, with payments since</c> once
    /// linked transactions have moved money in or out after it.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string ValueCaption(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        string valued = $"Valued {Day(asset.ValuedOn)}";
        if (asset.Value == ValueGiven(asset))
        {
            return valued;
        }

        return $"{valued}, with payments since";
    }

    /// <summary>
    /// Whether an asset of <paramref name="kind"/> can be an ISA, cash or investments.
    /// </summary>
    /// <param name="kind">What it is.</param>
    public static bool CanBeIsa(AssetKind kind) => kind is AssetKind.Investments or AssetKind.Cash;

    /// <summary>
    /// What's left of a property's value once its mortgages are paid off, below 0 for negative equity.
    /// </summary>
    /// <param name="asset">The property.</param>
    /// <param name="mortgages">The mortgages on it.</param>
    public static decimal Equity(Asset asset, IReadOnlyCollection<Debt> mortgages)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(mortgages);
        return asset.Value - mortgages.Sum(static x => x.Owed);
    }

    /// <summary>
    /// What equity is after, e.g. <c>After £180,000.00 owed on Mortgage</c> or <c>After £200,000.00 owed on 2
    /// mortgages</c>.
    /// </summary>
    /// <param name="mortgages">The mortgages on the property.</param>
    public static string EquityCaption(IReadOnlyCollection<Debt> mortgages)
    {
        ArgumentNullException.ThrowIfNull(mortgages);
        string owed = CurrencyFormatter.Format(mortgages.Sum(static x => x.Owed));
        if (mortgages.Count == 1)
        {
            return $"After {owed} owed on {mortgages.First().Name}";
        }

        return $"After {owed} owed on {mortgages.Count} mortgages";
    }

    /// <summary>
    /// A linked payment's day, account and who linked it, e.g. <c>3 Oct 2026 · Current account · Chosen by hand</c>.
    /// </summary>
    /// <param name="payment">The payment.</param>
    public static string PaymentSummary(AssetPaymentItem payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        DateOnly day = DateOnly.FromDateTime(payment.PaidAt.ToLocalTime());
        return $"{Day(day)} · {payment.AccountName} · {Reason(payment)}";
    }

    /// <summary>
    /// A payday line's day, e.g. <c>1 Dec 2026 · From your payday</c>.
    /// </summary>
    /// <param name="payment">What the line put in.</param>
    public static string PaydaySummary(AssetPaydayItem payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return $"{Day(payment.On)} · From your payday";
    }

    /// <summary>
    /// Whether anything's been paid into or taken out of the asset, by linked transactions or payday lines.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static bool HasPayments(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return asset.Payments.Count > 0 || asset.PaydayPayments.Count > 0;
    }

    /// <summary>
    /// The latest value given, before any payments since.
    /// </summary>
    /// <param name="asset">The asset.</param>
    private static decimal ValueGiven(Asset asset)
    {
        if (asset.Values.Count == 0)
        {
            return asset.Value;
        }

        return asset.Values[^1].Value;
    }

    /// <summary>
    /// How an asset reads where one is picked, with whose it is when it's someone else's, e.g. <c>Home · Jane
    /// Doe's</c>.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string PickerLabel(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (asset.SharedBy is { } sharedBy)
        {
            return $"{asset.Name} · {sharedBy}'s";
        }

        return asset.Name;
    }

    /// <summary>
    /// The asset a transaction is for, e.g. <c>Pension</c>, or <c>No asset</c> when the user said it's for none.
    /// </summary>
    /// <param name="asset">What's decided.</param>
    public static string Label(TransactionAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return asset.AssetName ?? "No asset";
    }

    /// <summary>
    /// What a transaction did to the asset by its amount, <c>Paid into</c> for money out of the account and
    /// <c>Taken out of</c> for money in.
    /// </summary>
    /// <param name="amount">The transaction's amount, negative for money out of the account.</param>
    public static string Direction(decimal amount)
    {
        if (amount > 0)
        {
            return "Taken out of";
        }

        return "Paid into";
    }

    /// <summary>
    /// The action that links a transaction to an asset, by which way the money went, e.g. <c>Pays into an asset</c>.
    /// </summary>
    /// <param name="amount">The transaction's amount, negative for money out of the account.</param>
    public static string ActionLabel(decimal amount)
    {
        if (amount > 0)
        {
            return "Taken out of an asset";
        }

        return "Pays into an asset";
    }

    /// <summary>
    /// Who said a transaction is for an asset, e.g. <c>Chosen by you</c> or <c>By your rule Pension</c>.
    /// </summary>
    /// <param name="asset">What's decided.</param>
    public static string Reason(TransactionAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (asset.DecidedBy == TransferDecidedBy.Rule)
        {
            return $"By {BillText.Whose(asset.OwnerName)} rule {asset.RuleName}";
        }

        return $"Chosen by {BillText.Who(asset.OwnerName)}";
    }

    /// <summary>
    /// Who linked a payment to the asset, e.g. <c>Chosen by you</c> or <c>By rule Pension</c>.
    /// </summary>
    /// <param name="payment">The payment.</param>
    public static string Reason(AssetPaymentItem payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        if (payment.DecidedBy == TransferDecidedBy.Rule)
        {
            return $"By rule {payment.RuleName}";
        }

        return "Chosen by hand";
    }

    /// <summary>
    /// The day, e.g. <c>3 Oct 2026</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
