namespace FinanceTracker.Client.Common.Modules;

/// <summary>
/// Something a module offers to do with what's typed into search, e.g. ask the AI about it. Shown after the results
/// while the user can use it.
/// </summary>
public interface ISearchAction
{
    /// <summary>
    /// The action's icon.
    /// </summary>
    string Icon { get; }

    /// <summary>
    /// Whether the user can use it now.
    /// </summary>
    Task<bool> IsAvailableAsync();

    /// <summary>
    /// What it says for <paramref name="query"/>, e.g. <c>Ask AI about "coffee"</c>.
    /// </summary>
    /// <param name="query">What's typed.</param>
    string LabelFor(string query);

    /// <summary>
    /// Where it goes for <paramref name="query"/>.
    /// </summary>
    /// <param name="query">What's typed.</param>
    string HrefFor(string query);
}
