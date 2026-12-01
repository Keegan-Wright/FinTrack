namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// The balances of the user's accounts over time, newest first.
/// </summary>
/// <param name="Balances">The balances, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="Note">Which days they're for, or that there are none.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record BalanceHistory(List<BalanceFound> Balances, bool MoreThanShown, string Note, string Link)
{
    /// <summary>
    /// The dates it covers in words.
    /// </summary>
    public required string Period { get; init; }

    /// <summary>
    /// The accounts it's narrowed to, null for all.
    /// </summary>
    public List<string>? OnAccounts { get; init; }
}
