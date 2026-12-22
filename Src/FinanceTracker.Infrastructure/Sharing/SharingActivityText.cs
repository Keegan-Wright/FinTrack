using FinanceTracker.Domain.Sharing;

namespace FinanceTracker.Infrastructure.Sharing;

/// <summary>
/// How a line of sharing activity reads after who did it, e.g. "changed the Food budget".
/// </summary>
internal static class SharingActivityText
{
    /// <summary>
    /// e.g. <c>changed the Food budget</c>, <c>changed 3 of your transactions</c> or <c>removed a bill</c>.
    /// </summary>
    /// <param name="change">What they did.</param>
    /// <param name="thing">The kind of thing.</param>
    /// <param name="thingIds">The things, each once.</param>
    /// <param name="names">The names known, by id.</param>
    public static string What(SharedChange change, SharedThing thing, IReadOnlyList<Guid> thingIds,
        IReadOnlyDictionary<Guid, string> names)
    {
        string verb = Verb(change);

        if (thingIds.Count > 1)
        {
            return $"{verb} {thingIds.Count} of your {Plural(thing)}";
        }

        if (names.TryGetValue(thingIds[0], out string? name))
        {
            return $"{verb} the {name} {Singular(thing)}";
        }

        return $"{verb} one of your {Plural(thing)}";
    }

    /// <summary>
    /// e.g. <c>changed</c>.
    /// </summary>
    /// <param name="change">What they did.</param>
    private static string Verb(SharedChange change) => change switch
    {
        SharedChange.Added => "added",
        SharedChange.Removed => "removed",
        _ => "changed"
    };

    /// <summary>
    /// e.g. <c>savings goal</c>.
    /// </summary>
    /// <param name="thing">The kind of thing.</param>
    private static string Singular(SharedThing thing) => thing switch
    {
        SharedThing.Transaction => "transaction",
        SharedThing.Account => "account",
        SharedThing.Tag => "tag",
        SharedThing.Bill => "bill",
        SharedThing.Debt => "debt",
        SharedThing.Rule => "rule",
        SharedThing.Budget => "budget",
        SharedThing.SavingsGoal => "savings goal",
        SharedThing.CalendarEvent => "calendar event",
        SharedThing.SavedView => "saved view",
        SharedThing.Asset => "asset",
        SharedThing.Renewal => "renewal",
        _ => "thing"
    };

    /// <summary>
    /// e.g. <c>savings goals</c>.
    /// </summary>
    /// <param name="thing">The kind of thing.</param>
    private static string Plural(SharedThing thing) => $"{Singular(thing)}s";
}
