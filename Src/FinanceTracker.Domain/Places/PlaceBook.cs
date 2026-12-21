namespace FinanceTracker.Domain.Places;

/// <summary>
/// How each of several people names places, for running their rules, as a rule's place is as its owner calls it.
/// </summary>
public sealed class PlaceBook
{
    private readonly Dictionary<Guid, PlaceNamer> _byPerson;

    /// <param name="renames">Everyone's renames.</param>
    public PlaceBook(IEnumerable<PlaceRename> renames)
    {
        ArgumentNullException.ThrowIfNull(renames);

        _byPerson = renames.GroupBy(static x => x.UserId)
            .ToDictionary(static x => x.Key, static x => new PlaceNamer(x));
    }

    /// <summary>
    /// A book where nobody's renamed anything, so places are as the bank names them.
    /// </summary>
    public static PlaceBook AsTheBankDoes() => new([]);

    /// <summary>
    /// How <paramref name="userId"/> names places. Made the first time someone without renames is asked for, so what
    /// it remembers is kept too.
    /// </summary>
    /// <param name="userId">The person.</param>
    public PlaceNamer For(Guid userId)
    {
        if (_byPerson.TryGetValue(userId, out PlaceNamer? namer))
        {
            return namer;
        }

        namer = PlaceNamer.AsTheBankDoes();
        _byPerson[userId] = namer;

        return namer;
    }
}
