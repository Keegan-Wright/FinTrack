using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// A rule in another app, or going to one, as far as both can say the same thing.
/// </summary>
/// <param name="Name">What it's called.</param>
/// <param name="MatchMode">Whether it needs all or any of its conditions.</param>
/// <param name="Conditions">What it tests.</param>
/// <param name="Actions">What it does.</param>
internal sealed record AppRule(string Name, RuleMatchMode MatchMode, List<AppRuleCondition> Conditions,
    List<AppRuleAction> Actions)
{
    /// <summary>
    /// Whether it runs.
    /// </summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// Whether later rules are skipped for a transaction it matches.
    /// </summary>
    public bool StopProcessing { get; init; }

    /// <summary>
    /// The part of it that doesn't move, null when it all does.
    /// </summary>
    public string? Without { get; init; }
}
