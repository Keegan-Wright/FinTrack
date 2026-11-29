namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Something an answer was worked out from, with the page it can be checked on.
/// </summary>
/// <param name="Name">What it is, e.g. <c>Transactions</c>.</param>
/// <param name="Path">The FinTrack page's path, e.g. <c>/Transactions</c>.</param>
public sealed record AiSource(string Name, string Path);
