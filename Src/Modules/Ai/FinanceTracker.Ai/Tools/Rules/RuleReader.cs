using System.Globalization;
using FinanceTracker.Contracts.Rules;

namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// Puts rules in words.
/// </summary>
/// <param name="names">The names of what they point at.</param>
internal sealed class RuleReader(RuleNames names)
{
    /// <summary>
    /// What a model sees of a rule.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="position">Where it runs, null for another person's.</param>
    public RuleFound Read(Rule rule, int? position) => new(position, rule.Name, rule.IsEnabled,
        rule.MatchMode.ToString(), rule.Conditions.ConvertAll(x => Read(rule, x)),
        rule.Actions.ConvertAll(x => Describe(rule, x)), rule.StopProcessing, rule.SharedBy);

    /// <summary>
    /// What a model sees of a condition.
    /// </summary>
    /// <param name="rule">Its rule.</param>
    /// <param name="condition">The condition.</param>
    private RuleConditionFound Read(Rule rule, RuleCondition condition)
    {
        string field = FieldName(condition.Field);
        string comparison = OperatorName(condition.Operator);

        switch (condition.Field)
        {
            case RuleField.Amount:
                return new RuleConditionFound(field, comparison, null, Amount(condition.Value),
                    Amount(condition.SecondValue));

            case RuleField.Type:
                bool isIn = string.Equals(condition.Value, "Credit", StringComparison.OrdinalIgnoreCase);

                return new RuleConditionFound(field, comparison, isIn ? "money in" : "money out", null, null);
            case RuleField.Account:
                Guid? account = Guid.TryParse(condition.Value, out Guid id) ? id : null;

                return new RuleConditionFound(field, comparison,
                    NameOf(rule, names.Accounts, account) ?? "a removed account", null, null);

            default:
                return new RuleConditionFound(field, comparison, condition.Value, null, null);
        }
    }

    /// <summary>
    /// An action in words.
    /// </summary>
    /// <param name="rule">Its rule.</param>
    /// <param name="action">The action.</param>
    private string Describe(Rule rule, RuleAction action) => action.Type switch
    {
        RuleActionType.AddTag =>
            $"Adds the tag {NameOf(rule, names.Tags, action.ClassificationId) ?? "that was deleted"}",
        RuleActionType.MarkAsTransfer => "Marks it as a transfer",
        RuleActionType.MarkNotATransfer => "Marks it as not a transfer",
        RuleActionType.HideClassification => $"Hides the bank's classification {action.BankClassification}",
        RuleActionType.PayBill => $"Pays the bill {NameOf(rule, names.Bills, action.BillId) ?? "that was deleted"}",
        RuleActionType.PayDebt =>
            $"Pays off the debt {NameOf(rule, names.Debts, action.DebtId) ?? "that was deleted"}",
        RuleActionType.SplitPart => DescribePart(rule, action),
        RuleActionType.AddNote => $"Gives it the note \"{action.Note}\"",
        RuleActionType.BelongTo => "Says it belongs to one person in the household, Just me leaving it out for others",
        _ => action.Type.ToString()
    };

    /// <summary>
    /// One part of a split in words, e.g. <c>Splits off 50%, tagged Groceries, for someone in the household</c>.
    /// </summary>
    /// <param name="rule">Its rule.</param>
    /// <param name="action">The split part.</param>
    private string DescribePart(Rule rule, RuleAction action)
    {
        string part = $"Splits off {action.Percent?.ToString("0.##", CultureInfo.InvariantCulture)}%";

        if (action.ClassificationId is not null)
        {
            part += $", tagged {NameOf(rule, names.Tags, action.ClassificationId) ?? "with a deleted tag"}";
        }

        if (action.HouseholdMemberId is not null)
        {
            part += ", for someone in the household who owes it back";
        }

        return part;
    }

    /// <summary>
    /// The name of what a rule points at, null when it's been removed. Another person's rule brings the names of what
    /// isn't the user's.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="own">The names the user has.</param>
    /// <param name="id">What it points at, null for nothing.</param>
    private static string? NameOf(Rule rule, IReadOnlyDictionary<Guid, string> own, Guid? id)
    {
        if (id is not { } key)
        {
            return null;
        }

        return rule.Names.GetValueOrDefault(key) ?? own.GetValueOrDefault(key);
    }

    /// <summary>
    /// An amount as a condition stores it, null when it isn't one.
    /// </summary>
    /// <param name="value">The amount.</param>
    private static decimal? Amount(string? value)
    {
        if (decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount))
        {
            return amount;
        }

        return null;
    }

    /// <summary>
    /// What a field is called.
    /// </summary>
    /// <param name="field">The field.</param>
    private static string FieldName(RuleField field) => field switch
    {
        RuleField.Counterparty => "Merchant or payee",
        RuleField.Type => "Money in or out",
        RuleField.ProviderClassification => "Bank's classification",
        RuleField.ProviderCategory => "Bank's code",
        _ => field.ToString()
    };

    /// <summary>
    /// What an operator is called.
    /// </summary>
    /// <param name="comparison">The operator.</param>
    private static string OperatorName(RuleOperator comparison) => comparison switch
    {
        RuleOperator.Equals => "is",
        RuleOperator.Contains => "contains",
        RuleOperator.StartsWith => "starts with",
        RuleOperator.EndsWith => "ends with",
        RuleOperator.Regex => "matches pattern",
        RuleOperator.GreaterThan => "is over",
        RuleOperator.LessThan => "is under",
        RuleOperator.Between => "is between",
        _ => comparison.ToString()
    };
}
