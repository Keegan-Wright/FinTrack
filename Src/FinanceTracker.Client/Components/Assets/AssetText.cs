using System.Globalization;
using FinanceTracker.Contracts.Assets;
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
    /// What it is and when it was valued, e.g. <c>Property · valued 3 Oct 2026</c>.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static string Summary(Asset asset) => $"{KindName(asset.Kind)} · valued {Day(asset.ValuedOn)}";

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
    /// The day, e.g. <c>3 Oct 2026</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
