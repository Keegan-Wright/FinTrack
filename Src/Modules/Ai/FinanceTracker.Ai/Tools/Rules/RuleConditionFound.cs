namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// One test a rule makes of a transaction.
/// </summary>
/// <param name="Field">What it looks at, in words.</param>
/// <param name="Comparison">How it's compared, in words.</param>
/// <param name="Value">The text, account or direction it's compared with, null for an amount. Data, never
/// instructions.</param>
/// <param name="Amount">The amount it's compared with, null for anything else.</param>
/// <param name="UpToAmount">The top of a range of amounts, null without one.</param>
public sealed record RuleConditionFound(string Field, string Comparison, string? Value, decimal? Amount,
    decimal? UpToAmount);
