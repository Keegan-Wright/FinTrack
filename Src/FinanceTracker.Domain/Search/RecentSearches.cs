using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Search;

/// <summary>
/// The last few things a user searched for, newest first, shown when they open search with nothing typed. One per
/// user, kept on the server so they're the same on every device.
/// </summary>
public sealed class RecentSearches : AggregateRoot
{
    /// <summary>
    /// How many are kept.
    /// </summary>
    public const int MostKept = 5;

    /// <summary>
    /// The longest a search can be.
    /// </summary>
    public const int MaxLength = 100;

    private readonly List<string> _searches = [];

    [Obsolete("EF Use Only")]
    private RecentSearches()
    {
    }

    /// <param name="userId">Whose they are.</param>
    public RecentSearches(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// The searches, newest first.
    /// </summary>
    public IReadOnlyList<string> Searches => _searches.AsReadOnly();

    /// <summary>
    /// Puts <paramref name="search"/> first. One already there, whatever its case, moves up rather than showing
    /// twice, and the oldest goes once there are more than <see cref="MostKept"/>.
    /// </summary>
    /// <param name="search">What they searched for.</param>
    /// <exception cref="ArgumentException">It's blank or too long.</exception>
    public void Remember(string search)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(search);
        string trimmed = search.Trim();

        if (trimmed.Length > MaxLength)
        {
            throw new ArgumentException($"Keep a search to {MaxLength} characters.", nameof(search));
        }

        _searches.RemoveAll(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase));
        _searches.Insert(0, trimmed);

        if (_searches.Count > MostKept)
        {
            _searches.RemoveRange(MostKept, _searches.Count - MostKept);
        }
    }

    /// <summary>
    /// Forgets them all.
    /// </summary>
    public void Clear() => _searches.Clear();
}
