namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// The user's rules, in the order they run, then those shared with them.
/// </summary>
/// <param name="Rules">The rules, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="Note">How rules work, or that there are none.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record RuleList(List<RuleFound> Rules, bool MoreThanShown, string Note, string Link);
