using System.ComponentModel;

namespace FinanceTracker.Contracts.Search;

/// <summary>
/// One of the user's things that search finds by name, e.g. their "Joint" account or "Groceries" budget.
/// </summary>
public class SearchName
{
    /// <summary>
    /// What kind of thing it is.
    /// </summary>
    [Description("What kind of thing it is")]
    public SearchNameKind Kind { get; init; }

    /// <summary>
    /// Its id.
    /// </summary>
    [Description("Its id")]
    public Guid Id { get; init; }

    /// <summary>
    /// What it's called.
    /// </summary>
    [Description("What it's called")]
    public required string Name { get; init; }

    /// <summary>
    /// What tells it apart from others called the same. For a document, its transaction's description.
    /// </summary>
    [Description("What tells it apart from others called the same. For a document, its transaction's description")]
    public string? Detail { get; init; }

    /// <summary>
    /// For a saved view, its filters as a link, e.g. <c>#tag=Bills</c>.
    /// </summary>
    [Description("For a saved view, its filters as a link")]
    public string? Link { get; init; }
}
