using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// One rule on its way between FinTrack and another app, built up a condition and an action at a time. A condition
/// that can't be said on the other side stops the whole rule, as it would match the wrong transactions without it. An
/// action that can't only goes missing, as long as another is left.
/// </summary>
internal sealed class AppRuleDraft
{
    private readonly RuleMatchMode _matchMode;
    private readonly List<AppRuleCondition> _conditions = [];
    private readonly List<AppRuleAction> _actions = [];
    private readonly List<string> _without = [];
    private string? _problem;

    /// <param name="matchMode">Whether it needs all or any of its conditions.</param>
    public AppRuleDraft(RuleMatchMode matchMode) => _matchMode = matchMode;

    /// <summary>
    /// The conditions so far.
    /// </summary>
    public IReadOnlyList<AppRuleCondition> Conditions => _conditions;

    /// <summary>
    /// The actions so far.
    /// </summary>
    public IReadOnlyList<AppRuleAction> Actions => _actions;

    /// <summary>
    /// Adds what one of its conditions became. More than one only means the same when the rule needs all of them.
    /// </summary>
    /// <param name="conditions">What it became, null when it can't be said.</param>
    /// <param name="problem">Why the rule is left out when it can't.</param>
    public void Add(List<AppRuleCondition>? conditions, string problem)
    {
        if (conditions is null)
        {
            _problem ??= problem;

            return;
        }

        if (_matchMode == RuleMatchMode.Any && conditions.Count != 1)
        {
            _problem ??= "Any one of its checks is enough, and one of them isn't a single check in the other app";

            return;
        }

        _conditions.AddRange(conditions);
    }

    /// <summary>
    /// Adds an action.
    /// </summary>
    /// <param name="action">The action.</param>
    public void Add(AppRuleAction action) => _actions.Add(action);

    /// <summary>
    /// Notes an action that can't move.
    /// </summary>
    /// <param name="what">What it does, e.g. renaming the payee.</param>
    public void LeaveOut(string what)
    {
        if (!_without.Contains(what))
        {
            _without.Add(what);
        }
    }

    /// <summary>
    /// Finishes the rule, adding it to <paramref name="rules"/> or to <paramref name="leftOut"/> with why.
    /// </summary>
    /// <param name="name">What it's called.</param>
    /// <param name="isEnabled">Whether it runs.</param>
    /// <param name="stopProcessing">Whether later rules are skipped once it matches.</param>
    /// <param name="rules">The rules that move.</param>
    /// <param name="leftOut">The rules that don't.</param>
    public void Finish(string name, bool isEnabled, bool stopProcessing, List<AppRule> rules,
        List<AppLeftOut> leftOut)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(leftOut);

        string? problem = Problem();

        if (problem is not null)
        {
            leftOut.Add(new AppLeftOut { Name = name, Reason = problem });

            return;
        }

        rules.Add(new AppRule(name, _matchMode, _conditions.Distinct().ToList(), _actions.Distinct().ToList())
        {
            IsEnabled = isEnabled,
            StopProcessing = stopProcessing,
            Without = _without.Count > 0 ? string.Join(" and ", _without) : null
        });
    }

    /// <summary>
    /// Why the rule can't move, null when it can.
    /// </summary>
    private string? Problem()
    {
        if (_problem is not null)
        {
            return _problem;
        }

        if (_actions.Count == 0 && _without.Count > 0)
        {
            return $"All it does is {string.Join(" and ", _without)}";
        }

        if (_actions.Count == 0 || _conditions.Count == 0)
        {
            return "It has nothing to check or nothing to do";
        }

        return null;
    }
}
