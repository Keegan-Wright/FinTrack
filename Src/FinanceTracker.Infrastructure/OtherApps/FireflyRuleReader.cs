using System.Globalization;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Reads Firefly III's rules. Each is a line of its own followed by one for each trigger and each action.
/// </summary>
internal sealed class FireflyRuleReader
{
    private const string NoAccounts = "It's about an account, and the transactions that say which are yours aren't here";

    private readonly HashSet<string> _ownAccounts;

    /// <param name="ownAccounts">The user's own accounts in the export, to tell them from shops.</param>
    public FireflyRuleReader(HashSet<string> ownAccounts) => _ownAccounts = ownAccounts;

    /// <summary>
    /// The rules that come over.
    /// </summary>
    public List<AppRule> Rules { get; } = [];

    /// <summary>
    /// The rules that can't, and why.
    /// </summary>
    public List<AppLeftOut> LeftOut { get; } = [];

    /// <summary>
    /// Reads the rules, in the order they run.
    /// </summary>
    /// <param name="table">The file.</param>
    public void Read(CsvTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        ILookup<string, CsvLine> byRule = table.Lines.ToLookup(x => table.Get(x, "rule_id"));

        List<CsvLine> rules = table.Lines
            .Where(x => table.Get(x, "row_contains") == "rule")
            .Select(x => InStep(table, x))
            .OrderBy(x => Number(table.Get(x, "group_id")))
            .ThenBy(x => Number(table.Get(x, "order")))
            .ToList();

        foreach (CsvLine rule in rules)
        {
            ReadRule(table, rule, byRule[table.Get(rule, "rule_id")].ToList());
        }
    }

    /// <summary>
    /// A rule's own line as its header says. Some versions write its group's name without a column for it, which
    /// puts everything after it one along.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    private static CsvLine InStep(CsvTable table, CsvLine line)
    {
        bool isInStep = table.Has("group_title") || int.TryParse(table.Get(line, "order"),
            CultureInfo.InvariantCulture, out _);

        if (isInStep)
        {
            return line;
        }

        int groupName = table.IndexOf("group_id") + 1;

        return line with { Fields = [.. line.Fields[..groupName], .. line.Fields[(groupName + 1)..]] };
    }

    /// <summary>
    /// Reads one rule.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="rule">Its own line.</param>
    /// <param name="lines">Every line about it.</param>
    private void ReadRule(CsvTable table, CsvLine rule, List<CsvLine> lines)
    {
        // A strict rule needs every trigger, otherwise any one is enough
        RuleMatchMode matchMode = RuleMatchMode.Any;

        if (FireflyReader.IsYes(table.Get(rule, "strict")))
        {
            matchMode = RuleMatchMode.All;
        }

        AppRuleDraft draft = new(matchMode);

        foreach (CsvLine line in lines.Where(x =>
                     table.Get(x, "row_contains") == "trigger" && FireflyReader.IsYes(table.Get(x, "trigger_active"))))
        {
            string type = table.Get(line, "trigger_type");

            // When it runs rather than what it looks for, e.g. on a new transaction
            if (type == "user_action")
            {
                continue;
            }

            (List<AppRuleCondition>? conditions, string problem) = ReadTrigger(type, table.Get(line, "trigger_value"));
            draft.Add(conditions, problem);
        }

        foreach (CsvLine line in lines.Where(x =>
                     table.Get(x, "row_contains") == "action" && FireflyReader.IsYes(table.Get(x, "action_active"))))
        {
            ReadAction(table.Get(line, "action_type"), table.Get(line, "action_value"), draft);
        }

        draft.Finish(table.GetOrNull(rule, "title") ?? "Unnamed", FireflyReader.IsYes(table.Get(rule, "active")),
            FireflyReader.IsYes(table.Get(rule, "stop_processing")), Rules, LeftOut);
    }

    /// <summary>
    /// What one trigger is in FinTrack, null with why when it can't be said.
    /// </summary>
    /// <param name="type">What it looks at and how, e.g. description_contains.</param>
    /// <param name="value">What it looks for.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) ReadTrigger(string type, string value)
    {
        if (type.StartsWith('-') || type.EndsWith("_not", StringComparison.Ordinal))
        {
            return (null, "FinTrack's rules can't check that something isn't so");
        }

        string notKnown = $"It checks {type.Replace('_', ' ')}, which FinTrack's rules can't";

        if (value.Length == 0)
        {
            return (null, notKnown);
        }

        switch (type)
        {
            case "description" or "description_is":
                return (Description(RuleOperator.Equals, value), notKnown);
            case "description_contains":
                return (Description(RuleOperator.Contains, value), notKnown);
            case "description_starts":
                return (Description(RuleOperator.StartsWith, value), notKnown);
            case "description_ends":
                return (Description(RuleOperator.EndsWith, value), notKnown);
            case "amount" or "amount_is" or "amount_exactly":
                return (Amount(value, static x => new AmountRange(x, x)), notKnown);
            case "amount_less" or "amount_max" or "less":
                return (Amount(value, static x => new AmountRange(null, x)), notKnown);
            case "amount_more" or "amount_min" or "more":
                return (Amount(value, static x => new AmountRange(x, null)), notKnown);
            case "type" or "transaction_type":
                return (Type(value), "It's about transfers, which FinTrack finds itself");
            case "account_is":
                return (Account(value, null), NoAccounts);
            case "source_account_is" or "from_account_is":
                return (Account(value, TransactionType.Debit), NoAccounts);
            case "destination_account_is" or "to_account_is":
                return (Account(value, TransactionType.Credit), NoAccounts);

            case "account_contains" or "source" or "from" or "source_account_contains" or "from_account_contains"
                or "destination" or "to" or "destination_account_contains" or "to_account_contains":
                return (OtherAccount(value), "It looks for part of an account's name");

            default:
                return (null, notKnown);
        }
    }

    /// <summary>
    /// A condition on the description.
    /// </summary>
    /// <param name="operator">How it's compared.</param>
    /// <param name="value">What with.</param>
    private static List<AppRuleCondition> Description(RuleOperator @operator, string value) =>
        [new AppRuleCondition(RuleField.Description, @operator, value)];

    /// <summary>
    /// A condition on the amount, whichever way the money went, as Firefly's have no sign.
    /// </summary>
    /// <param name="value">The amount as written.</param>
    /// <param name="range">The amounts it takes.</param>
    private static List<AppRuleCondition>? Amount(string value, Func<decimal, AmountRange> range)
    {
        if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out decimal amount))
        {
            return null;
        }

        return range(Math.Abs(amount)).Conditions();
    }

    /// <summary>
    /// A condition on which way the money went, null for a transfer.
    /// </summary>
    /// <param name="value">The kind of transaction.</param>
    private static List<AppRuleCondition>? Type(string value)
    {
        if (string.Equals(value, "withdrawal", StringComparison.OrdinalIgnoreCase))
        {
            return [AmountRange.TypeIs(TransactionType.Debit)];
        }

        if (string.Equals(value, "deposit", StringComparison.OrdinalIgnoreCase))
        {
            return [AmountRange.TypeIs(TransactionType.Credit)];
        }

        return null;
    }

    /// <summary>
    /// A condition on an account. One of the user's own is that account, with money leaving or arriving when it says
    /// which. A shop's is looked for in the description, as FinTrack has no accounts for them. Null when there are no
    /// transactions to tell which are the user's own.
    /// </summary>
    /// <param name="value">The account's name.</param>
    /// <param name="type">Which way the money went if it's the user's own, null for either.</param>
    private List<AppRuleCondition>? Account(string value, TransactionType? type)
    {
        if (_ownAccounts.Count == 0)
        {
            return null;
        }

        if (!_ownAccounts.Contains(value))
        {
            return Description(RuleOperator.Contains, value);
        }

        List<AppRuleCondition> conditions = [new(RuleField.Account, RuleOperator.Equals, value)];

        if (type is not null)
        {
            conditions.Add(AmountRange.TypeIs(type.Value));
        }

        return conditions;
    }

    /// <summary>
    /// A condition on part of a shop's name, looked for in the description, null when it could be part of the user's
    /// own account's.
    /// </summary>
    /// <param name="value">The part of the name.</param>
    private List<AppRuleCondition>? OtherAccount(string value)
    {
        if (_ownAccounts.Any(x => x.Contains(value, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        return Description(RuleOperator.Contains, value);
    }

    /// <summary>
    /// Adds one action to the rule, or notes what doesn't come over.
    /// </summary>
    /// <param name="type">What it does, e.g. set_category.</param>
    /// <param name="value">What with.</param>
    /// <param name="draft">The rule.</param>
    private static void ReadAction(string type, string value, AppRuleDraft draft)
    {
        if (type is "set_category" or "add_tag" or "set_budget" && value.Length > 0)
        {
            draft.Add(new AppRuleAction(RuleActionType.AddTag, value));

            return;
        }

        if (type == "set_notes" && value.Length is > 0 and <= RuleAction.MaxNoteLength)
        {
            draft.Add(new AppRuleAction(RuleActionType.AddNote, value));

            return;
        }

        if (type == "convert_transfer")
        {
            draft.Add(new AppRuleAction(RuleActionType.MarkAsTransfer));

            return;
        }

        draft.LeaveOut(type.Replace('_', ' '));
    }

    /// <summary>
    /// A whole number, 0 when it isn't one.
    /// </summary>
    /// <param name="value">The number as written.</param>
    private static int Number(string value)
    {
        if (int.TryParse(value, CultureInfo.InvariantCulture, out int number))
        {
            return number;
        }

        return 0;
    }
}
