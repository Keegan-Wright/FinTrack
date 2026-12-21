using System.Globalization;
using FinanceTracker.Contracts.Places;

namespace FinanceTracker.Client.Components.Reports;

/// <summary>
/// How the places view words a place, and finds one.
/// </summary>
public static class PlaceWords
{
    /// <summary>
    /// How often and when it was last visited, e.g. "12 visits, last on 5 Dec 2026".
    /// </summary>
    /// <param name="place">The place.</param>
    public static string Visits(PlaceSummary place)
    {
        ArgumentNullException.ThrowIfNull(place);

        string day = place.LastVisit.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

        if (place.Visits == 1)
        {
            return $"1 visit, on {day}";
        }

        return $"{place.Visits.ToString("n0", CultureInfo.CurrentCulture)} visits, last on {day}";
    }

    /// <summary>
    /// Whether the place's name, or a name the bank gives it, has <paramref name="search"/> in. Every place does for
    /// an empty search.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="search">What's searched for.</param>
    public static bool Matches(PlaceSummary place, string? search)
    {
        ArgumentNullException.ThrowIfNull(place);

        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }

        string trimmed = search.Trim();

        return place.Name.Contains(trimmed, StringComparison.CurrentCultureIgnoreCase) ||
               place.BankNames.Any(x => x.Contains(trimmed, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>
    /// The place in <paramref name="places"/> that's <paramref name="previous"/>, after a refresh or a rename. The
    /// same name, or else one with a name the bank gave it. Null when none is.
    /// </summary>
    /// <param name="places">The places now.</param>
    /// <param name="previous">The place before, null for none.</param>
    public static PlaceSummary? SameAs(IEnumerable<PlaceSummary> places, PlaceSummary? previous)
    {
        ArgumentNullException.ThrowIfNull(places);

        if (previous is null)
        {
            return null;
        }

        List<PlaceSummary> list = places.ToList();

        PlaceSummary? sameName = list.Find(x =>
            string.Equals(x.Name, previous.Name, StringComparison.OrdinalIgnoreCase));

        if (sameName is not null)
        {
            return sameName;
        }

        return list.Find(x => x.BankNames.Intersect(previous.BankNames, StringComparer.Ordinal).Any());
    }

    /// <summary>
    /// The address of a new rule for the place.
    /// </summary>
    /// <param name="place">The place.</param>
    public static string RuleLink(PlaceSummary place)
    {
        ArgumentNullException.ThrowIfNull(place);

        return $"Rules/new?place={Uri.EscapeDataString(place.Name)}";
    }

    /// <summary>
    /// What going back to a bank's name does, taking it out of a merge, or undoing a rename.
    /// </summary>
    /// <param name="place">The place.</param>
    public static string ResetLabel(PlaceSummary place)
    {
        ArgumentNullException.ThrowIfNull(place);

        if (place.BankNames.Count > 1)
        {
            return "Take out";
        }

        return "Use this name";
    }
}
