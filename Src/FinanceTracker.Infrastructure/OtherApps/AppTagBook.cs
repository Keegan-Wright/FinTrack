using FinanceTracker.Domain.Classifications;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// The user's tags as another app's come over, each found by <see cref="AppTags.Key"/> or made the first time
/// something needs it, so only tags in use are made.
/// </summary>
internal sealed class AppTagBook
{
    private readonly Guid _userId;
    private readonly Dictionary<string, CustomClassification> _tags = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _spellings = new(StringComparer.Ordinal);

    /// <param name="userId">The user.</param>
    /// <param name="existing">Their tags.</param>
    /// <param name="names">Every tag's name in the export, the ones with a space kept over a <c>#tag</c>'s dash.</param>
    public AppTagBook(Guid userId, IEnumerable<CustomClassification> existing, IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(names);

        _userId = userId;

        foreach (CustomClassification tag in existing)
        {
            _tags.TryAdd(AppTags.Key(tag.Tag), tag);
        }

        foreach (string name in names)
        {
            string key = AppTags.Key(name);

            if (!_spellings.ContainsKey(key) || name.Trim().Contains(' '))
            {
                _spellings[key] = name.Trim();
            }
        }
    }

    /// <summary>
    /// The tags made so far.
    /// </summary>
    public List<CustomClassification> Made { get; } = [];

    /// <summary>
    /// The tag with a name, made when the user hasn't got it. Null when the name has nothing in it but <c>#</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    public CustomClassification? Get(string name)
    {
        string key = AppTags.Key(name);

        if (key.Length == 0)
        {
            return null;
        }

        if (!_tags.TryGetValue(key, out CustomClassification? tag))
        {
            tag = new CustomClassification(_userId, _spellings.GetValueOrDefault(key, name.Trim()));
            _tags.Add(key, tag);
            Made.Add(tag);
        }

        return tag;
    }

    /// <summary>
    /// The tags with these names, each once.
    /// </summary>
    /// <param name="names">The names.</param>
    public List<CustomClassification> Get(IEnumerable<string> names) =>
        names.Select(Get).OfType<CustomClassification>().Distinct().ToList();

    /// <summary>
    /// Forgets the tags made after the first <paramref name="count"/>, for something that isn't coming over after all.
    /// </summary>
    /// <param name="count">How many to keep.</param>
    public void KeepFirst(int count)
    {
        foreach (CustomClassification tag in Made.Skip(count))
        {
            _tags.Remove(AppTags.Key(tag.Tag));
        }

        Made.RemoveRange(count, Made.Count - count);
    }
}
