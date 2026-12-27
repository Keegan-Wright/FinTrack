using System.Text.RegularExpressions;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Turns the user's rules into ones another app can have. Other apps only have the bank's description to go by, so a
/// merchant or place is looked for in that.
/// </summary>
internal sealed partial class FinTrackRules
{
    private readonly OtherApp _app;
    private readonly Dictionary<Guid, string> _tags;
    private readonly Dictionary<Guid, string> _accounts;

    /// <param name="app">The app they're for.</param>
    /// <param name="tags">The tags' names by id.</param>
    /// <param name="accounts">The names of the accounts going, by id.</param>
    public FinTrackRules(OtherApp app, Dictionary<Guid, string> tags, Dictionary<Guid, string> accounts)
    {
        _app = app;
        _tags = tags;
        _accounts = accounts;
    }

    /// <summary>
    /// Adds a rule to <paramref name="rules"/>, or to <paramref name="leftOut"/> with why.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="rules">The rules that go.</param>
    /// <param name="leftOut">The rules that don't.</param>
    public void Add(Rule rule, List<AppRule> rules, List<AppLeftOut> leftOut)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(leftOut);

        // Only Firefly III can keep a rule that's turned off
        if (!rule.IsEnabled && _app != OtherApp.Firefly)
        {
            leftOut.Add(new AppLeftOut { Name = rule.Name, Reason = "It's turned off" });

            return;
        }

        AppRuleDraft draft = new(rule.MatchMode);

        foreach (RuleCondition condition in rule.Conditions)
        {
            (List<AppRuleCondition>? converted, string problem) = Convert(condition, rule.MatchMode);
            draft.Add(converted, problem);
        }

        foreach (RuleAction action in rule.Actions)
        {
            Convert(action, draft);
        }

        if (rule.StopProcessing && _app == OtherApp.Actual)
        {
            draft.LeaveOut("skip later rules");
        }

        draft.Finish(rule.Name, rule.IsEnabled, rule.StopProcessing, rules, leftOut);
    }

    /// <summary>
    /// What a condition is in the other app, null with why when it can't be said.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="matchMode">Whether the rule needs all or any of them.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) Convert(RuleCondition condition,
        RuleMatchMode matchMode)
    {
        AppRuleCondition same = new(condition.Field, condition.Operator, condition.Value, condition.SecondValue,
            condition.IgnoreCase);

        switch (condition.Field)
        {
            case RuleField.Description:
                return Text(same);
            case RuleField.Counterparty or RuleField.Place:
                return Text(InDescription(same));
            case RuleField.Type:
                return ([same], "");
            case RuleField.Amount:
                return Amount(same, matchMode);
            case RuleField.Account:
                return Account(condition.Value);
            default:
                return (null, "It looks at the bank's own category, which only FinTrack has");
        }
    }

    /// <summary>
    /// A merchant or place's name looked for in the description, which has more than the name in it.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private static AppRuleCondition InDescription(AppRuleCondition condition)
    {
        RuleOperator @operator = RuleOperator.Contains;

        if (condition.Operator == RuleOperator.Regex)
        {
            @operator = RuleOperator.Regex;
        }

        return condition with { Field = RuleField.Description, Operator = @operator };
    }

    /// <summary>
    /// A condition on the description. Firefly III has no patterns, and Actual reads them in lower case, which turns
    /// some round, e.g. <c>\S</c>.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) Text(AppRuleCondition condition)
    {
        if (condition.Operator == RuleOperator.Regex)
        {
            if (_app == OtherApp.Firefly)
            {
                return (null, "It looks for a pattern, which Firefly III's rules can't");
            }

            if (_app == OtherApp.Actual && UpperCaseEscape().IsMatch(condition.Value))
            {
                return (null, "Its pattern has something Actual reads differently");
            }
        }

        return ([condition], "");
    }

    /// <summary>
    /// A condition on the amount. Firefly III has no between, so it takes two triggers, which only works when the
    /// rule needs all of them.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="matchMode">Whether the rule needs all or any of them.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) Amount(AppRuleCondition condition,
        RuleMatchMode matchMode)
    {
        if (_app == OtherApp.Firefly && condition.Operator == RuleOperator.Between && matchMode == RuleMatchMode.Any)
        {
            return (null, "Firefly III's rules can't check for between two amounts or something else");
        }

        return ([condition], "");
    }

    /// <summary>
    /// A condition on the account, by its name.
    /// </summary>
    /// <param name="accountId">Its id.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) Account(string accountId)
    {
        if (!Guid.TryParse(accountId, out Guid id) || !_accounts.TryGetValue(id, out string? name))
        {
            return (null, "It's about an account that isn't going");
        }

        return ([new AppRuleCondition(RuleField.Account, RuleOperator.Equals, name)], "");
    }

    /// <summary>
    /// Adds what an action is in the other app, or notes what doesn't go.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="draft">The rule.</param>
    private void Convert(RuleAction action, AppRuleDraft draft)
    {
        switch (action.Type)
        {
            case RuleActionType.AddTag:
                ConvertTag(action, draft);
                break;
            case RuleActionType.AddNote:
                draft.Add(new AppRuleAction(RuleActionType.AddNote, action.Note));
                break;
            case RuleActionType.MarkAsTransfer or RuleActionType.MarkNotATransfer:
                draft.LeaveOut("say whether it's a transfer");
                break;
            case RuleActionType.HideClassification:
                draft.LeaveOut("hide the bank's category");
                break;
            case RuleActionType.PayBill:
                draft.LeaveOut("pay a bill");
                break;
            case RuleActionType.PayDebt:
                draft.LeaveOut("pay off a debt");
                break;
            case RuleActionType.SplitPart:
                draft.LeaveOut("split it");
                break;
            case RuleActionType.BelongTo:
                draft.LeaveOut("say who it belongs to");
                break;
            default:
                draft.LeaveOut("link an asset");
                break;
        }
    }

    /// <summary>
    /// Adds a tag. Actual sets one category, so only the first goes.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="draft">The rule.</param>
    private void ConvertTag(RuleAction action, AppRuleDraft draft)
    {
        if (action.ClassificationId is not { } tagId || !_tags.TryGetValue(tagId, out string? tag))
        {
            draft.LeaveOut("add a tag that's gone");

            return;
        }

        if (_app == OtherApp.Actual && draft.Actions.Any(static x => x.Type == RuleActionType.AddTag))
        {
            draft.LeaveOut("add more than one tag");

            return;
        }

        draft.Add(new AppRuleAction(RuleActionType.AddTag, tag));
    }

    [GeneratedRegex(@"\\[A-Z]")]
    private static partial Regex UpperCaseEscape();
}
