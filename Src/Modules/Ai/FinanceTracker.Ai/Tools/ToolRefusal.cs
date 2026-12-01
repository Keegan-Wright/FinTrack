using FinanceTracker.Ai.Tools.Lookups;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// What a tool answers instead of a result when it was asked for something the user doesn't have, or given something
/// it doesn't take, so a model that guessed can't take what comes back as the answer.
/// </summary>
/// <param name="Problem">What's wrong, and what to do.</param>
/// <param name="Tags">The user's tags, null when the tags were fine.</param>
/// <param name="Accounts">The user's accounts, null when the accounts were fine.</param>
public sealed record ToolRefusal(string Problem, List<string>? Tags = null, List<AccountFound>? Accounts = null)
{
    /// <summary>
    /// The user's banks, null when the banks were fine.
    /// </summary>
    public List<string>? Banks { get; init; }

    /// <summary>
    /// The names there are to choose from, e.g. of the user's debts, null when the name was fine.
    /// </summary>
    public List<string>? Names { get; init; }

    /// <summary>
    /// What it was given that it doesn't take, null when that was fine.
    /// </summary>
    public List<string>? UnknownArguments { get; init; }
}
