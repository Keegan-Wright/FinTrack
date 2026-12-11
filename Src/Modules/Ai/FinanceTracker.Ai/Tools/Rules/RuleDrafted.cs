namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// A rule drafted from what the user asked for, not saved, with what it would change and the link that opens it in
/// the rule editor for them to check and save.
/// </summary>
/// <param name="Rule">The rule, in words.</param>
/// <param name="WouldChange">How many of the user's transactions it would change if applied to them now.</param>
/// <param name="LeftAlone">How many it matches but won't tag, as the user tagged them themselves.</param>
/// <param name="Examples">Some of those it would change, newest first.</param>
/// <param name="Note">What happens next.</param>
/// <param name="Link">The rule editor with the draft filled in.</param>
/// <param name="OpenLabel">What the chat's button opening <paramref name="Link"/> says.</param>
public sealed record RuleDrafted(RuleFound Rule, int WouldChange, int LeftAlone, List<RuleDraftMatch> Examples,
    string Note, string Link, string OpenLabel);
