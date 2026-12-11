namespace FinanceTracker.Contracts.Search;

/// <summary>
/// A search to remember among the user's recent ones. Validated by <see cref="Validation.RememberSearchValidator"/>.
/// </summary>
public class RememberSearch
{
    /// <summary>
    /// The longest a search can be.
    /// </summary>
    public const int MaxLength = 100;

    /// <summary>
    /// What they searched for.
    /// </summary>
    public string Search { get; set; } = string.Empty;
}
