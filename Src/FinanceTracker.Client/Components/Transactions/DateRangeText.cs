using System.Globalization;
using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// How a date range reads, in <see cref="DateRangeField"/> and on a pinned view.
/// </summary>
public static class DateRangeText
{
    /// <summary>
    /// e.g. <c>Last 3 months</c> for a quick pick, <c>1 Nov 2026 – 30 Nov 2026</c>, <c>From 1 Nov 2026</c>, or
    /// <paramref name="none"/> without dates.
    /// </summary>
    /// <param name="range">The range, null for any time.</param>
    /// <param name="none">What any time reads as.</param>
    public static string For(DateRange? range, string none)
    {
        // A quick pick says which, as it moves with the days
        if (range is PresetDateRange preset)
        {
            return preset.Label;
        }

        DateTime? start = range?.Start;
        DateTime? end = range?.End;

        if (start is { } from && end is { } until)
        {
            return $"{Format(from)} – {Format(until)}";
        }

        if (start is { } onlyFrom)
        {
            return $"From {Format(onlyFrom)}";
        }

        if (end is { } onlyUntil)
        {
            return $"Until {Format(onlyUntil)}";
        }

        return none;
    }

    /// <summary>
    /// A day, e.g. <c>17 Nov 2026</c>.
    /// </summary>
    /// <param name="date">The day.</param>
    private static string Format(DateTime date) => date.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
