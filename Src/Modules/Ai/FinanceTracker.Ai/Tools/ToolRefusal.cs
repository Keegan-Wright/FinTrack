using FinanceTracker.Ai.Tools.Lookups;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// What a tool answers instead of a result when it was asked for a tag or account the user doesn't have, or given
/// something it doesn't take, so a model that guessed can't take what comes back as the answer.
/// </summary>
/// <param name="Problem">What's wrong, and what to do.</param>
/// <param name="Tags">The user's tags, null when the tags were fine.</param>
/// <param name="Accounts">The user's accounts, null when the accounts were fine.</param>
public sealed record ToolRefusal(string Problem, List<string>? Tags, List<AccountFound>? Accounts)
{
    /// <summary>
    /// What it was given that it doesn't take, null when that was fine.
    /// </summary>
    public List<string>? UnknownArguments { get; init; }
}
