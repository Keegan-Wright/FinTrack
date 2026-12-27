using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// One of an <see cref="AppRule"/>'s conditions. Like <see cref="RuleCondition"/>, but an account is by name.
/// </summary>
/// <param name="Field">The description, amount, type or account.</param>
/// <param name="Operator">How it's compared.</param>
/// <param name="Value">What it's compared with, an account's name for an account.</param>
/// <param name="SecondValue">The top of a range, null for the rest.</param>
/// <param name="IgnoreCase">Whether text ignores case.</param>
internal sealed record AppRuleCondition(RuleField Field, RuleOperator Operator, string Value,
    string? SecondValue = null, bool IgnoreCase = true);
