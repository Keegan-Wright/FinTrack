namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Another app's category as a tag. Apps group their categories, so two groups can each have one called the same.
/// </summary>
internal static class CategoryName
{
    /// <summary>
    /// The tag's name, with its group when that's what tells it apart, e.g. <c>Other (Car)</c>.
    /// </summary>
    /// <param name="name">The category.</param>
    /// <param name="group">Its group, null when that isn't known.</param>
    /// <param name="isShared">Whether another group has one with the same name.</param>
    public static string For(string name, string? group, bool isShared)
    {
        if (!isShared || string.IsNullOrWhiteSpace(group))
        {
            return name;
        }

        return $"{name} ({group.Trim()})";
    }
}
