using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Validation;
using FluentValidation.Results;

namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// Turns what a model asked a rule to do, with names for what it points at, into a rule the editor can open. Never
/// saves it.
/// </summary>
/// <param name="names">The user's accounts, tags, bills and debts, by id.</param>
internal sealed class RuleDraftBuilder(RuleNames names)
{
    /// <summary>
    /// The rule asked for, or a <see cref="ToolRefusal"/> saying what's wrong with it.
    /// </summary>
    /// <param name="asked">What the model asked for.</param>
    public object Build(RuleAsked asked)
    {
        List<RuleCondition> conditions = [];

        foreach (DraftCondition condition in asked.Conditions)
        {
            object built = Build(condition);

            if (built is ToolRefusal refusal)
            {
                return refusal;
            }

            conditions.Add((RuleCondition)built);
        }

        object actions = BuildActions(asked);

        if (actions is ToolRefusal actionRefusal)
        {
            return actionRefusal;
        }

        SaveRule rule = new()
        {
            Name = NameFor(asked, conditions),
            MatchMode = asked.MatchAny ? RuleMatchMode.Any : RuleMatchMode.All,
            Conditions = conditions,
            Actions = (List<RuleAction>)actions
        };

        ValidationResult result = new SaveRuleValidator().Validate(rule);

        if (!result.IsValid)
        {
            string problems = string.Join(". ", result.Errors.Select(static x => x.ErrorMessage).Distinct());

            return new ToolRefusal($"The rule can't be drafted like that, so nothing was drafted. {problems}.");
        }

        return rule;
    }

    /// <summary>
    /// One condition, with an account's name turned into its id.
    /// </summary>
    /// <param name="condition">The condition asked for.</param>
    private object Build(DraftCondition condition)
    {
        string value = condition.Value.Trim();

        if (condition.Field == RuleField.Account)
        {
            Guid? account = IdOf(names.Accounts, value);

            if (account is null)
            {
                return NameMatch.Refuse("account", value, names.Accounts.Values);
            }

            value = account.Value.ToString();
        }

        if (condition.Field == RuleField.Type)
        {
            value = TypeOf(value);
        }

        return new RuleCondition
        {
            Field = condition.Field,
            Operator = condition.Operator,
            Value = value,
            SecondValue = string.IsNullOrWhiteSpace(condition.UpTo) ? null : condition.UpTo.Trim(),
            IgnoreCase = true
        };
    }

    /// <summary>
    /// What the rule does, with names turned into ids, or a <see cref="ToolRefusal"/>.
    /// </summary>
    /// <param name="asked">What the model asked for.</param>
    private object BuildActions(RuleAsked asked)
    {
        List<RuleAction> actions = [];

        foreach (string tag in asked.AddTags)
        {
            Guid? tagId = IdOf(names.Tags, tag);

            if (tagId is null)
            {
                return NameMatch.Refuse("tag", tag, names.Tags.Values);
            }

            actions.Add(new RuleAction { Type = RuleActionType.AddTag, ClassificationId = tagId });
        }

        if (asked.Transfer is { } transfer)
        {
            RuleActionType type = transfer ? RuleActionType.MarkAsTransfer : RuleActionType.MarkNotATransfer;
            actions.Add(new RuleAction { Type = type });
        }

        if (!string.IsNullOrWhiteSpace(asked.PayBill))
        {
            Guid? billId = IdOf(names.Bills, asked.PayBill);

            if (billId is null)
            {
                return NameMatch.Refuse("bill", asked.PayBill, names.Bills.Values);
            }

            actions.Add(new RuleAction { Type = RuleActionType.PayBill, BillId = billId });
        }

        if (!string.IsNullOrWhiteSpace(asked.PayDebt))
        {
            Guid? debtId = IdOf(names.Debts, asked.PayDebt);

            if (debtId is null)
            {
                return NameMatch.Refuse("debt", asked.PayDebt, names.Debts.Values);
            }

            actions.Add(new RuleAction { Type = RuleActionType.PayDebt, DebtId = debtId });
        }

        if (!string.IsNullOrWhiteSpace(asked.Note))
        {
            actions.Add(new RuleAction { Type = RuleActionType.AddNote, Note = asked.Note.Trim() });
        }

        return actions;
    }

    /// <summary>
    /// The name asked for, or the first condition's value, so the user sees what it's about.
    /// </summary>
    /// <param name="asked">What the model asked for.</param>
    /// <param name="conditions">The conditions built.</param>
    private string NameFor(RuleAsked asked, List<RuleCondition> conditions)
    {
        if (!string.IsNullOrWhiteSpace(asked.Name))
        {
            return asked.Name.Trim();
        }

        if (conditions.Count == 0)
        {
            return string.Empty;
        }

        RuleCondition first = conditions[0];

        if (first.Field == RuleField.Account && Guid.TryParse(first.Value, out Guid accountId))
        {
            return names.Accounts.GetValueOrDefault(accountId, first.Value);
        }

        return first.Value;
    }

    /// <summary>
    /// The id of the one thing <paramref name="name"/> clearly means, null when it means none or more than one.
    /// </summary>
    /// <param name="named">The things, by id.</param>
    /// <param name="name">The name asked for.</param>
    private static Guid? IdOf(IReadOnlyDictionary<Guid, string> named, string name)
    {
        string? found = NameMatch.Find(named.Values.ToList(), name, static x => x);

        if (found is null)
        {
            return null;
        }

        return named.First(x => x.Value == found).Key;
    }

    /// <summary>
    /// Debit or Credit for money out or in, however the model put it. Anything else as it was, for the validator.
    /// </summary>
    /// <param name="value">The value asked for.</param>
    private static string TypeOf(string value)
    {
        string[] money = value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (money.Contains("out") || money.Contains("debit"))
        {
            return "Debit";
        }

        if (money.Contains("in") || money.Contains("credit"))
        {
            return "Credit";
        }

        return value;
    }
}
