namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// The user's banks, by name.
/// </summary>
/// <param name="Banks">The banks.</param>
/// <param name="Note">What a connection's state means, or that there are no banks.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record BankList(List<BankSummary> Banks, string Note, string Link);
