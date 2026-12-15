namespace FinanceTracker.Contracts.Sharing;

/// <summary>
/// How the signed in user sees their household in the money views, Including household or Just me.
/// </summary>
public sealed record SharingView
{
    /// <summary>
    /// Including household, their household's money shows beside their own. That's the accounts and what's shared
    /// with them, and everyone's income. Just me when false, only their own.
    /// </summary>
    public required bool IncludesShared { get; init; }
}
