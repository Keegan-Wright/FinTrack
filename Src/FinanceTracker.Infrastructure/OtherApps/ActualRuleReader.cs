using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Reads Actual Budget's rules, each a list of conditions and one of actions as JSON. They have no names, so each is
/// named after what it looks for and the category it sets, e.g. <c>Corner shop as Groceries</c>.
/// </summary>
internal sealed class ActualRuleReader
{
    /// <summary>
    /// How near an amount has to be for Actual to call it about the same.
    /// </summary>
    private const decimal AboutTheSame = 0.075m;

    private const string NotKnown = "It checks something FinTrack's rules can't";
    private const string IsNot = "FinTrack's rules can't check that something isn't so";

    private readonly Dictionary<string, string> _accounts;
    private readonly Dictionary<string, string> _categories;
    private readonly Dictionary<string, string> _payees;
    private readonly Dictionary<string, string> _transferPayees;

    /// <param name="accounts">The accounts' names by id.</param>
    /// <param name="categories">The categories' names by id.</param>
    /// <param name="payees">The payees' names by id.</param>
    /// <param name="transferPayees">The account each transfer payee stands for, by the payee's id.</param>
    public ActualRuleReader(Dictionary<string, string> accounts, Dictionary<string, string> categories,
        Dictionary<string, string> payees, Dictionary<string, string> transferPayees)
    {
        _accounts = accounts;
        _categories = categories;
        _payees = payees;
        _transferPayees = transferPayees;
    }

    /// <summary>
    /// The rules that come over.
    /// </summary>
    public List<AppRule> Rules { get; } = [];

    /// <summary>
    /// The rules that can't, and why.
    /// </summary>
    public List<AppLeftOut> LeftOut { get; } = [];

    /// <summary>
    /// Reads the rules.
    /// </summary>
    /// <param name="rows">Each one's stage, conditions, whether it needs all of them, and actions.</param>
    public void Read(List<string?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (string?[] row in rows)
        {
            try
            {
                using JsonDocument conditions = JsonDocument.Parse(row[1] ?? "[]");
                using JsonDocument actions = JsonDocument.Parse(row[3] ?? "[]");
                ReadRule(conditions.RootElement, actions.RootElement, row[2] == "or", names);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException
                                           or FormatException)
            {
                LeftOut.Add(new AppLeftOut { Name = "A rule", Reason = "It can't be read" });
            }
        }
    }

    /// <summary>
    /// Reads one rule. Those behind Actual's schedules are left alone, as they aren't the user's own.
    /// </summary>
    /// <param name="conditions">Its conditions.</param>
    /// <param name="actions">Its actions.</param>
    /// <param name="matchAny">Whether any one condition is enough.</param>
    /// <param name="names">The names used so far, added to.</param>
    private void ReadRule(JsonElement conditions, JsonElement actions, bool matchAny, HashSet<string> names)
    {
        if (actions.EnumerateArray().Any(static x => Text(x, "op") == "link-schedule"))
        {
            return;
        }

        AppRuleDraft draft = new(matchAny ? RuleMatchMode.Any : RuleMatchMode.All);

        foreach (JsonElement condition in conditions.EnumerateArray())
        {
            (List<AppRuleCondition>? read, string problem) = ReadCondition(condition);
            draft.Add(read, problem);
        }

        foreach (JsonElement action in actions.EnumerateArray())
        {
            ReadAction(action, draft);
        }

        draft.Finish(Unique(Name(conditions, draft), names), isEnabled: true, stopProcessing: false, Rules, LeftOut);
    }

    /// <summary>
    /// What one condition is in FinTrack, null with why when it can't be said.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) ReadCondition(JsonElement condition)
    {
        string op = Text(condition, "op") ?? "";

        if (op is "isNot" or "doesNotContain" or "notOneOf" or "hasNoneOfTags")
        {
            return (null, IsNot);
        }

        if (!condition.TryGetProperty("value", out JsonElement value))
        {
            return (null, NotKnown);
        }

        switch (Text(condition, "field"))
        {
            case "imported_description" or "imported_payee" or "payee_name":
                return (ReadText(op, value), NotKnown);
            case "description" or "payee":
                return ReadPayee(op, value);
            case "acct" or "account":
                return (ReadAccount(op, value), "It looks at more than one account");
            case "amount" or "amount-inflow" or "amount-outflow":
                return (ReadAmount(op, value, condition), "It takes money in and out in a way FinTrack's rules can't");
            case "notes":
                return (null, "It looks at notes, which FinTrack's rules can't");
            case "date":
                return (null, "It looks at the date, which FinTrack's rules can't");
            default:
                return (null, NotKnown);
        }
    }

    /// <summary>
    /// A condition on the bank's description. Any of several texts becomes one pattern.
    /// </summary>
    /// <param name="op">How it's compared.</param>
    /// <param name="value">What with.</param>
    private static List<AppRuleCondition>? ReadText(string op, JsonElement value)
    {
        if (op == "oneOf")
        {
            return OneOf(Strings(value), wholeText: true);
        }

        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            return null;
        }

        if (op == "matches")
        {
            return [ReadPattern(value.GetString()!)];
        }

        RuleOperator? @operator = op switch
        {
            "is" => RuleOperator.Equals,
            "contains" => RuleOperator.Contains,
            _ => null
        };

        if (@operator is null)
        {
            return null;
        }

        return [new AppRuleCondition(RuleField.Description, @operator.Value, value.GetString()!)];
    }

    /// <summary>
    /// A pattern, as plain starts or ends with when that's all it says, which is easier to read and change.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    private static AppRuleCondition ReadPattern(string pattern)
    {
        if (pattern.StartsWith('^') && IsPlain(pattern[1..]))
        {
            return new AppRuleCondition(RuleField.Description, RuleOperator.StartsWith, pattern[1..]);
        }

        if (pattern.EndsWith('$') && IsPlain(pattern[..^1]))
        {
            return new AppRuleCondition(RuleField.Description, RuleOperator.EndsWith, pattern[..^1]);
        }

        return new AppRuleCondition(RuleField.Description, RuleOperator.Regex, pattern);
    }

    /// <summary>
    /// Whether text in a pattern only stands for itself.
    /// </summary>
    /// <param name="text">The text.</param>
    private static bool IsPlain(string text) =>
        text.Length > 0 && text.All(static x => char.IsLetterOrDigit(x) || x is ' ' or '-' or '\'' or '&');

    /// <summary>
    /// A condition on the payee, whose name is looked for in the bank's description, as FinTrack has no payees.
    /// </summary>
    /// <param name="op">How it's compared.</param>
    /// <param name="value">The payee's id, several of them, or text.</param>
    private (List<AppRuleCondition>? Conditions, string Problem) ReadPayee(string op, JsonElement value)
    {
        if (op is "contains" or "matches")
        {
            return (ReadText(op, value), NotKnown);
        }

        if (op is not ("is" or "oneOf"))
        {
            return (null, NotKnown);
        }

        List<string> ids = Strings(value);

        if (ids.Exists(_transferPayees.ContainsKey))
        {
            return (null, "It's about a transfer, which FinTrack finds itself");
        }

        List<string> names = ids.Select(x => _payees.GetValueOrDefault(x)).OfType<string>().ToList();

        if (names.Count == 0 || names.Count != ids.Count)
        {
            return (null, "Its payee isn't there any more");
        }

        return (OneOf(names, wholeText: false), NotKnown);
    }

    /// <summary>
    /// A condition that the description is, or has in it, one of several texts.
    /// </summary>
    /// <param name="texts">The texts.</param>
    /// <param name="wholeText">Whether it has to be the whole description.</param>
    private static List<AppRuleCondition>? OneOf(List<string> texts, bool wholeText)
    {
        if (texts.Count == 0)
        {
            return null;
        }

        if (texts.Count == 1)
        {
            RuleOperator @operator = wholeText ? RuleOperator.Equals : RuleOperator.Contains;

            return [new AppRuleCondition(RuleField.Description, @operator, texts[0])];
        }

        string pattern = string.Join('|', texts.Select(Regex.Escape));

        if (wholeText)
        {
            pattern = $"^(?:{pattern})$";
        }

        return [new AppRuleCondition(RuleField.Description, RuleOperator.Regex, pattern)];
    }

    /// <summary>
    /// A condition on the account.
    /// </summary>
    /// <param name="op">How it's compared.</param>
    /// <param name="value">The account's id, or several.</param>
    private List<AppRuleCondition>? ReadAccount(string op, JsonElement value)
    {
        if (op is not ("is" or "oneOf"))
        {
            return null;
        }

        List<string> ids = Strings(value);

        if (ids.Count != 1 || !_accounts.TryGetValue(ids[0], out string? name))
        {
            return null;
        }

        return [new AppRuleCondition(RuleField.Account, RuleOperator.Equals, name)];
    }

    /// <summary>
    /// A condition on the amount, in pence with money out negative unless it says it's only for money in or out.
    /// </summary>
    /// <param name="op">How it's compared.</param>
    /// <param name="value">The amount, or two of them.</param>
    /// <param name="condition">The condition, for which way the money goes.</param>
    private static List<AppRuleCondition>? ReadAmount(string op, JsonElement value, JsonElement condition)
    {
        if (Range(op, value) is not { } range)
        {
            return null;
        }

        string? field = Text(condition, "field");

        if (field == "amount-outflow" || HasOption(condition, "outflow"))
        {
            return [AmountRange.TypeIs(TransactionType.Debit), .. range.Conditions()];
        }

        if (field == "amount-inflow" || HasOption(condition, "inflow"))
        {
            return [AmountRange.TypeIs(TransactionType.Credit), .. range.Conditions()];
        }

        return range.SignedConditions();
    }

    /// <summary>
    /// The amounts a condition takes, null when it can't be read.
    /// </summary>
    /// <param name="op">How it's compared.</param>
    /// <param name="value">The amount in pence, or two of them.</param>
    private static AmountRange? Range(string op, JsonElement value)
    {
        if (op == "isbetween")
        {
            decimal first = value.GetProperty("num1").GetDecimal() / 100;
            decimal second = value.GetProperty("num2").GetDecimal() / 100;

            return new AmountRange(Math.Min(first, second), Math.Max(first, second));
        }

        decimal pence = value.GetDecimal();
        decimal near = Math.Round(Math.Abs(pence) * AboutTheSame, MidpointRounding.AwayFromZero);

        switch (op)
        {
            case "is":
                return new AmountRange(pence / 100, pence / 100);
            case "isapprox":
                return new AmountRange((pence - near) / 100, (pence + near) / 100);
            case "gt":
                return new AmountRange((pence + 1) / 100, null);
            case "gte":
                return new AmountRange(pence / 100, null);
            case "lt":
                return new AmountRange(null, (pence - 1) / 100);
            case "lte":
                return new AmountRange(null, pence / 100);
            default:
                return null;
        }
    }

    /// <summary>
    /// Adds one action to the rule, or notes what doesn't come over.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="draft">The rule.</param>
    private void ReadAction(JsonElement action, AppRuleDraft draft)
    {
        string op = Text(action, "op") ?? "";
        string? field = Text(action, "field");
        string? value = Text(action, "value");

        if (op == "set" && field == "category")
        {
            if (value is not null && _categories.TryGetValue(value, out string? category))
            {
                draft.Add(new AppRuleAction(RuleActionType.AddTag, category));
            }
            else
            {
                draft.LeaveOut("set a category that's gone");
            }

            return;
        }

        if (op == "set" && field == "notes" && !string.IsNullOrWhiteSpace(value) &&
            value.Trim().Length <= RuleAction.MaxNoteLength)
        {
            draft.Add(new AppRuleAction(RuleActionType.AddNote, value.Trim()));

            return;
        }

        draft.LeaveOut(What(op, field));
    }

    /// <summary>
    /// What an action that can't come over does.
    /// </summary>
    /// <param name="op">The action.</param>
    /// <param name="field">What it changes.</param>
    private static string What(string op, string? field)
    {
        if (op == "set" && field is "description" or "payee")
        {
            return "rename the payee";
        }

        if (op == "set-split-amount")
        {
            return "split it";
        }

        if (op is "append-notes" or "prepend-notes")
        {
            return "add to the note";
        }

        if (op == "delete-transaction")
        {
            return "delete it";
        }

        return "change something FinTrack's rules can't";
    }

    /// <summary>
    /// What a rule is called, after the first text or payee it looks for and what it does.
    /// </summary>
    /// <param name="conditions">Its conditions as Actual has them.</param>
    /// <param name="draft">The rule as read so far.</param>
    private string Name(JsonElement conditions, AppRuleDraft draft)
    {
        string looksFor = conditions.EnumerateArray()
            .Select(LooksFor)
            .FirstOrDefault(static x => x is not null) ?? WithoutText(draft);

        string? tag = draft.Actions.FirstOrDefault(static x => x.Type == RuleActionType.AddTag)?.Text;

        if (tag is null)
        {
            return looksFor;
        }

        return $"{looksFor} as {tag}";
    }

    /// <summary>
    /// What a rule that looks for no text is called.
    /// </summary>
    /// <param name="draft">The rule.</param>
    private static string WithoutText(AppRuleDraft draft)
    {
        if (draft.Conditions.Any(static x => x.Field == RuleField.Amount))
        {
            return "Amount";
        }

        return "Rule";
    }

    /// <summary>
    /// The text or payee a condition looks for, null when it's about something else.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private string? LooksFor(JsonElement condition)
    {
        if (Text(condition, "field") is not ("imported_description" or "imported_payee" or "payee_name"
                or "description" or "payee") || !condition.TryGetProperty("value", out JsonElement value))
        {
            return null;
        }

        string? first = Strings(value).FirstOrDefault(static x => !string.IsNullOrWhiteSpace(x));

        if (first is null)
        {
            return null;
        }

        return _payees.GetValueOrDefault(first) ?? _transferPayees.GetValueOrDefault(first) ?? first.Trim('^', '$');
    }

    /// <summary>
    /// A name no other rule has, numbered when it's taken, e.g. Corner shop as Groceries (2).
    /// </summary>
    /// <param name="name">The name wanted.</param>
    /// <param name="names">The names used so far, added to.</param>
    private static string Unique(string name, HashSet<string> names)
    {
        string unique = name;
        int number = 1;

        while (!names.Add(unique))
        {
            number++;
            unique = $"{name} ({number.ToString(CultureInfo.InvariantCulture)})";
        }

        return unique;
    }

    /// <summary>
    /// A text property, null when it's missing or something else.
    /// </summary>
    /// <param name="element">What it's on.</param>
    /// <param name="name">The property.</param>
    private static string? Text(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    /// <summary>
    /// Whether a condition has an option turned on.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="name">The option.</param>
    private static bool HasOption(JsonElement condition, string name) =>
        condition.TryGetProperty("options", out JsonElement options) &&
        options.ValueKind == JsonValueKind.Object &&
        options.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    /// <summary>
    /// The texts in a value that's one of them or a list.
    /// </summary>
    /// <param name="value">The value.</param>
    private static List<string> Strings(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            return [value.GetString()!];
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(static x => x.ValueKind == JsonValueKind.String)
            .Select(static x => x.GetString()!)
            .ToList();
    }
}
