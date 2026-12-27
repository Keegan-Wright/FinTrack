using System.Text.RegularExpressions;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Tags as other apps write them. Some have one category a transaction and take the rest as <c>#tags</c> in its note,
/// which can't have spaces.
/// </summary>
internal static partial class AppTags
{
    /// <summary>
    /// What a tag is known by whichever way it's written, so <c>Eating out</c>, <c>eating out</c> and
    /// <c>#Eating-out</c> are the same one.
    /// </summary>
    /// <param name="name">The tag.</param>
    public static string Key(string name) => Dashed(name).ToUpperInvariant();

    /// <summary>
    /// The tag as it goes in a note, e.g. <c>#Eating-out</c>.
    /// </summary>
    /// <param name="name">The tag.</param>
    public static string Hashtag(string name) => $"#{Dashed(name)}";

    /// <summary>
    /// A note with tags after it, null when there's neither.
    /// </summary>
    /// <param name="note">The note, null for none.</param>
    /// <param name="tags">The tags.</param>
    public static string? Append(string? note, IEnumerable<string> tags)
    {
        List<string> words = tags.Select(Hashtag).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (!string.IsNullOrWhiteSpace(note))
        {
            words.Insert(0, note.Trim());
        }

        if (words.Count == 0)
        {
            return null;
        }

        return string.Join(' ', words);
    }

    /// <summary>
    /// The <c>#tags</c> in a note, without their <c>#</c>. A number alone isn't one, e.g. order <c>#1234</c>.
    /// </summary>
    /// <param name="note">The note, null for none.</param>
    public static List<string> In(string? note)
    {
        if (string.IsNullOrEmpty(note))
        {
            return [];
        }

        return HashtagPattern().Matches(note)
            .Select(static x => x.Groups[1].Value)
            .Where(static x => !x.All(char.IsDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The note without <c>#tags</c> at its end, as <see cref="Append"/> adds them, null when that's all it was.
    /// </summary>
    /// <param name="note">The note, null for none.</param>
    public static string? WithoutTrailing(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        string left = TrailingPattern().Replace(note, "").Trim();

        if (left.Length == 0)
        {
            return null;
        }

        return left;
    }

    /// <summary>
    /// The name with dashes for spaces and no <c>#</c>.
    /// </summary>
    /// <param name="name">The tag.</param>
    private static string Dashed(string name) =>
        SpacePattern().Replace(name.Replace("#", "", StringComparison.Ordinal).Trim(), "-");

    [GeneratedRegex(@"(?<!\S)#([^\s#]+)")]
    private static partial Regex HashtagPattern();

    [GeneratedRegex(@"((^|\s+)#(?!\d+(\s|$))[^\s#]+)+\s*$")]
    private static partial Regex TrailingPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacePattern();
}
