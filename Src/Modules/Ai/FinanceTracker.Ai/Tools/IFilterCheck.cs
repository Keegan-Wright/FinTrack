namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Checks the tags, accounts and banks a tool was asked for against the user's own.
/// </summary>
public interface IFilterCheck
{
    /// <summary>
    /// The tags by the user's own names for them, ignoring capital letters, and the accounts, or why they can't be
    /// used.
    /// </summary>
    /// <param name="asked">What was asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<CheckedFilters> CheckAsync(AskedFilters asked, CancellationToken cancellationToken);

    /// <summary>
    /// The user's tags with the name a model gave as text to look for in descriptions, which is never what a tag is.
    /// </summary>
    /// <param name="text">The text, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<string>> TagsNamedAsync(string? text, CancellationToken cancellationToken);

    /// <summary>
    /// The accounts asked for, those with the banks asked for when there are any, or why they can't be used.
    /// </summary>
    /// <param name="accountIds">The accounts, null or empty for all.</param>
    /// <param name="banks">The banks, null or empty for all.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<CheckedFilters> CheckAccountsAsync(List<Guid>? accountIds, List<string>? banks,
        CancellationToken cancellationToken);
}
