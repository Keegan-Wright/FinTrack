namespace FinanceTracker.Ai.Tools.SavedViews;

/// <summary>
/// A saved view drafted from what the user asked for, not saved, with the link that opens the transactions page with
/// its filters and asks them to save it.
/// </summary>
/// <param name="Name">The name it's offered with, which the user can change.</param>
/// <param name="Filters">What it keeps to, in words.</param>
/// <param name="Note">What happens next.</param>
/// <param name="Link">The transactions page with the filters on, asking to save them as a view.</param>
/// <param name="OpenLabel">What the chat's button opening <paramref name="Link"/> says.</param>
public sealed record SavedViewDrafted(string Name, List<string> Filters, string Note, string Link, string OpenLabel);
