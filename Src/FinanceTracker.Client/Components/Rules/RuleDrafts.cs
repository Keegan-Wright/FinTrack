using FinanceTracker.Contracts.Rules;

namespace FinanceTracker.Client.Components.Rules;

/// <summary>
/// The <see cref="SaveRule"/> a rule is edited as, copied so changes on screen don't reach the rule shown elsewhere.
/// </summary>
public static class RuleDrafts
{
    /// <summary>
    /// A rule to start from one condition on the merchant and one tag to add.
    /// </summary>
    public static SaveRule New() => new()
    {
        Conditions = [NewCondition(RuleField.Counterparty)],
        Actions = [new RuleAction { Type = RuleActionType.AddTag }]
    };

    /// <summary>
    /// A rule for one place, named after it, adding one tag.
    /// </summary>
    /// <param name="place">The place, as the Places report names it.</param>
    public static SaveRule ForPlace(string place)
    {
        RuleCondition condition = NewCondition(RuleField.Place);
        condition.Value = place;

        return new SaveRule
        {
            Name = place,
            Conditions = [condition],
            Actions = [new RuleAction { Type = RuleActionType.AddTag }]
        };
    }

    /// <summary>
    /// A copy of <paramref name="rule"/> to edit.
    /// </summary>
    /// <param name="rule">The rule.</param>
    public static SaveRule From(Rule rule) => new()
    {
        Name = rule.Name,
        IsEnabled = rule.IsEnabled,
        MatchMode = rule.MatchMode,
        StopProcessing = rule.StopProcessing,
        Conditions = rule.Conditions.Select(Copy).ToList(),
        Actions = rule.Actions
            .Select(static x => new RuleAction
            {
                Type = x.Type,
                ClassificationId = x.ClassificationId,
                BankClassification = x.BankClassification,
                BillId = x.BillId,
                DebtId = x.DebtId,
                Percent = x.Percent,
                HouseholdMemberId = x.HouseholdMemberId,
                Note = x.Note,
                AssetId = x.AssetId
            })
            .ToList()
    };

    /// <summary>
    /// <paramref name="rule"/> on or off with everything else as it is, for the switch on the list.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="isEnabled">Whether it runs.</param>
    public static SaveRule WithEnabled(Rule rule, bool isEnabled)
    {
        SaveRule draft = From(rule);
        draft.IsEnabled = isEnabled;

        return draft;
    }

    /// <summary>
    /// A blank condition on <paramref name="field"/> with its usual operator, money out for a type.
    /// </summary>
    /// <param name="field">The field.</param>
    public static RuleCondition NewCondition(RuleField field) => new()
    {
        Field = field,
        Operator = RuleText.OperatorsFor(field)[0],
        Value = field == RuleField.Type ? "Debit" : string.Empty
    };

    /// <summary>
    /// A copy of <paramref name="condition"/>.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private static RuleCondition Copy(RuleCondition condition) => new()
    {
        Field = condition.Field,
        Operator = condition.Operator,
        Value = condition.Value,
        SecondValue = condition.SecondValue,
        IgnoreCase = condition.IgnoreCase
    };
}
