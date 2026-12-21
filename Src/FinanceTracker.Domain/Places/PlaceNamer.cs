namespace FinanceTracker.Domain.Places;

/// <summary>
/// Names places as one user does, the name from the bank's description unless they renamed it, see
/// <see cref="PlaceRename"/>. Remembers the descriptions it's named, as the same shop comes up again and again, so
/// one isn't shared between threads.
/// </summary>
public sealed class PlaceNamer
{
    private readonly Dictionary<string, string> _renames;
    private readonly Dictionary<string, string> _named = new(StringComparer.Ordinal);

    /// <param name="renames">The user's renames.</param>
    public PlaceNamer(IEnumerable<PlaceRename> renames)
    {
        ArgumentNullException.ThrowIfNull(renames);
        _renames = renames.ToDictionary(static x => x.Key, static x => x.Name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Names places as the bank does, for someone who hasn't renamed any.
    /// </summary>
    public static PlaceNamer AsTheBankDoes() => new([]);

    /// <summary>
    /// The place a transaction with <paramref name="description"/> was at, as the user calls it.
    /// </summary>
    /// <param name="description">The bank's description.</param>
    public string NameOf(string description)
    {
        ArgumentNullException.ThrowIfNull(description);

        if (_named.TryGetValue(description, out string? named))
        {
            return named;
        }

        string name = Renamed(PlaceNames.Name(description));
        _named[description] = name;

        return name;
    }

    /// <summary>
    /// What the user calls the place the bank names <paramref name="bankName"/>, the same when they haven't renamed it.
    /// </summary>
    /// <param name="bankName">The place's name from the bank's descriptions, see <see cref="PlaceNames.Name"/>.</param>
    public string Renamed(string bankName)
    {
        ArgumentNullException.ThrowIfNull(bankName);

        return _renames.GetValueOrDefault(PlaceNames.Key(bankName)) ?? bankName;
    }
}
