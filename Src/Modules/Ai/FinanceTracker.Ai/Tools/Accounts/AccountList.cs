namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// The user's accounts, by bank then name.
/// </summary>
/// <param name="Accounts">The accounts.</param>
/// <param name="Note">How to read the balances, or that there are no accounts.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record AccountList(List<AccountSummary> Accounts, string Note, string Link);
