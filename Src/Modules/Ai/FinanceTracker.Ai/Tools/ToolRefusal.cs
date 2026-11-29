using FinanceTracker.Ai.Tools.Lookups;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// What a tool answers instead of a result when it was asked for a tag or account the user doesn't have, so a model
/// that guessed one can't take finding nothing as the answer.
/// </summary>
/// <param name="Problem">What's wrong, and what to do.</param>
/// <param name="Tags">The user's tags, null when the tags were fine.</param>
/// <param name="Accounts">The user's accounts, null when the accounts were fine.</param>
public sealed record ToolRefusal(string Problem, List<string>? Tags, List<AccountFound>? Accounts);
