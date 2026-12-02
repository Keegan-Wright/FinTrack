namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// One of the user's rules.
/// </summary>
/// <param name="Position">Where it runs, 1 first. Null for another person's.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsOn">Whether it runs.</param>
/// <param name="Matches">Whether a transaction has to meet All or Any of the conditions.</param>
/// <param name="Conditions">What it tests.</param>
/// <param name="Actions">What it does to a matching transaction, in words.</param>
/// <param name="StopsLaterRules">Whether later rules are skipped for a transaction it matches.</param>
/// <param name="SharedBy">Who shares it with the user, null when it's their own.</param>
public sealed record RuleFound(int? Position, string Name, bool IsOn, string Matches,
    List<RuleConditionFound> Conditions, List<string> Actions, bool StopsLaterRules, string? SharedBy);
