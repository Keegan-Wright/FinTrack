using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Rules;

/// <summary>
/// How rules read on screen. Their fields and operators by name, and a line describing what each one does.
/// </summary>
public static class RuleText
{
    private static readonly RuleOperator[] TextOperators =
    [
        RuleOperator.Contains, RuleOperator.Equals, RuleOperator.StartsWith, RuleOperator.EndsWith, RuleOperator.Regex
    ];

    private static readonly RuleOperator[] AmountOperators =
        [RuleOperator.Equals, RuleOperator.GreaterThan, RuleOperator.LessThan, RuleOperator.Between];

    private static readonly RuleOperator[] EqualsOnly = [RuleOperator.Equals];

    /// <summary>
    /// A place is usually chosen whole, so "is" comes first.
    /// </summary>
    private static readonly RuleOperator[] PlaceOperators =
    [
        RuleOperator.Equals, RuleOperator.Contains, RuleOperator.StartsWith, RuleOperator.EndsWith, RuleOperator.Regex
    ];

    /// <summary>
    /// The fields in the order they're offered, the ones people reach for first.
    /// </summary>
    public static IReadOnlyList<RuleField> Fields { get; } =
    [
        RuleField.Counterparty, RuleField.Place, RuleField.Description, RuleField.Amount, RuleField.Type,
        RuleField.Account, RuleField.Category, RuleField.ProviderClassification, RuleField.ProviderCategory
    ];

    /// <summary>
    /// What a field is called.
    /// </summary>
    /// <param name="field">The field.</param>
    public static string FieldName(RuleField field) => field switch
    {
        RuleField.Counterparty => "Merchant or payee",
        RuleField.Place => "Place",
        RuleField.Description => "Description",
        RuleField.Amount => "Amount",
        RuleField.Type => "Money in or out",
        RuleField.Account => "Account",
        RuleField.Category => "Category",
        RuleField.ProviderClassification => "Bank's classification",
        RuleField.ProviderCategory => "Bank's code",
        _ => field.ToString()
    };

    /// <summary>
    /// What an operator is called.
    /// </summary>
    /// <param name="operator">The operator.</param>
    public static string OperatorName(RuleOperator @operator) => @operator switch
    {
        RuleOperator.Equals => "is",
        RuleOperator.Contains => "contains",
        RuleOperator.StartsWith => "starts with",
        RuleOperator.EndsWith => "ends with",
        RuleOperator.Regex => "matches pattern",
        RuleOperator.GreaterThan => "is over",
        RuleOperator.LessThan => "is under",
        RuleOperator.Between => "is between",
        _ => @operator.ToString()
    };

    /// <summary>
    /// What a match mode is called.
    /// </summary>
    /// <param name="matchMode">The match mode.</param>
    public static string MatchModeName(RuleMatchMode matchMode) => matchMode == RuleMatchMode.Any ? "any" : "all";

    /// <summary>
    /// Whether an action links an asset, paid into or a running cost of.
    /// </summary>
    /// <param name="type">The action's type.</param>
    public static bool IsForAsset(RuleActionType type) =>
        type is RuleActionType.PayIntoAsset or RuleActionType.AssetCost;

    /// <summary>
    /// What an action is called.
    /// </summary>
    /// <param name="type">The action's type.</param>
    public static string ActionName(RuleActionType type) => type switch
    {
        RuleActionType.AddTag => "Add tag",
        RuleActionType.MarkAsTransfer => "Mark as a transfer",
        RuleActionType.MarkNotATransfer => "Mark as not a transfer",
        RuleActionType.HideClassification => "Hide bank classification",
        RuleActionType.PayBill => "Pay bill",
        RuleActionType.PayDebt => "Pay off debt",
        RuleActionType.PayIntoAsset => "Pay into asset",
        RuleActionType.SplitPart => "Split off a part",
        RuleActionType.AddNote => "Add note",
        RuleActionType.BelongTo => "Belongs to",
        RuleActionType.AssetCost => "Running cost of asset",
        _ => type.ToString()
    };

    /// <summary>
    /// e.g. <c>The parts add up to 100%</c>, or how far off they are.
    /// </summary>
    /// <param name="total">What the parts add up to.</param>
    public static string SplitTotalText(decimal total)
    {
        string percent = Percent(total);

        if (total == 100)
        {
            return $"The parts add up to {percent}";
        }

        return $"The parts add up to {percent}, they need to make 100%";
    }

    /// <summary>
    /// A percentage as a rule shows it, e.g. <c>50%</c> or <c>33.33%</c>.
    /// </summary>
    /// <param name="percent">The percentage.</param>
    private static string Percent(decimal percent) => $"{percent.ToString("0.##", CultureInfo.CurrentCulture)}%";

    /// <summary>
    /// The operators that suit <paramref name="field"/>, as <c>RuleConditionValidator</c> allows, the usual one first.
    /// </summary>
    /// <param name="field">The field.</param>
    public static IReadOnlyList<RuleOperator> OperatorsFor(RuleField field)
    {
        if (field == RuleField.Place)
        {
            return PlaceOperators;
        }

        if (IsText(field))
        {
            return TextOperators;
        }

        if (field == RuleField.Amount)
        {
            return AmountOperators;
        }

        return EqualsOnly;
    }

    /// <summary>
    /// Whether <paramref name="field"/> is compared as text, so case can matter.
    /// </summary>
    /// <param name="field">The field.</param>
    public static bool IsText(RuleField field) => field is RuleField.Description or RuleField.Category
        or RuleField.ProviderCategory or RuleField.ProviderClassification or RuleField.Counterparty
        or RuleField.Place;

    /// <summary>
    /// e.g. <c>Merchant or payee contains "tesco"</c> or <c>Amount is between 5.00 and 50.00</c>.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="accountNames">The user's accounts by id. An account not in it reads as removed.</param>
    public static string Describe(RuleCondition condition, IReadOnlyDictionary<Guid, string> accountNames)
    {
        string subject = $"{FieldName(condition.Field)} {OperatorName(condition.Operator)}";

        switch (condition.Field)
        {
            case RuleField.Amount when condition.Operator == RuleOperator.Between:
                return $"{subject} {Amount(condition.Value)} and {Amount(condition.SecondValue)}";
            case RuleField.Amount:
                return $"{subject} {Amount(condition.Value)}";
            case RuleField.Type:
                return $"{FieldName(condition.Field)} is {TypeName(condition.Value)}";
            case RuleField.Account:
                return $"{subject} {AccountName(condition.Value, accountNames)}";
            default:
                return $"{subject} \"{condition.Value}\"";
        }
    }

    /// <param name="action">The action.</param>
    /// <param name="tagNames">The user's tags by id. A tag not in it reads as deleted.</param>
    /// <param name="billNames">The user's bills by id. A bill not in it reads as deleted.</param>
    /// <param name="debtNames">The user's debts by id. A debt not in it reads as deleted.</param>
    /// <param name="memberNames">The user's household members by id. One not in it reads as someone.</param>
    /// <param name="assetNames">The user's assets by id. An asset not in it reads as deleted.</param>
    public static string Describe(RuleAction action, IReadOnlyDictionary<Guid, string> tagNames,
        IReadOnlyDictionary<Guid, string>? billNames = null, IReadOnlyDictionary<Guid, string>? debtNames = null,
        IReadOnlyDictionary<Guid, string>? memberNames = null, IReadOnlyDictionary<Guid, string>? assetNames = null)
    {
        if (action.Type == RuleActionType.SplitPart)
        {
            return DescribePart(action, tagNames, memberNames);
        }

        if (action.Type == RuleActionType.AddNote)
        {
            return $"Add note \"{action.Note}\"";
        }

        if (action.Type == RuleActionType.BelongTo)
        {
            string? member = null;

            if (action.HouseholdMemberId is { } memberId)
            {
                member = memberNames?.GetValueOrDefault(memberId);
            }

            return $"Belongs to {member ?? "someone in the household"}";
        }

        if (action.Type == RuleActionType.HideClassification)
        {
            return $"Hide bank classification {action.BankClassification}";
        }

        if (action.Type == RuleActionType.PayBill)
        {
            if (action.BillId is { } billId && billNames?.TryGetValue(billId, out string? billName) == true)
            {
                return $"Pay bill {billName}";
            }

            return "Pay a deleted bill";
        }

        if (action.Type == RuleActionType.PayDebt)
        {
            if (action.DebtId is { } debtId && debtNames?.TryGetValue(debtId, out string? debtName) == true)
            {
                return $"Pay off debt {debtName}";
            }

            return "Pay off a deleted debt";
        }

        if (action.Type == RuleActionType.PayIntoAsset)
        {
            if (action.AssetId is { } assetId && assetNames?.TryGetValue(assetId, out string? assetName) == true)
            {
                return $"Pay into asset {assetName}";
            }

            return "Pay into a deleted asset";
        }

        if (action.Type == RuleActionType.AssetCost)
        {
            if (action.AssetId is { } assetId && assetNames?.TryGetValue(assetId, out string? assetName) == true)
            {
                return $"Running cost of {assetName}";
            }

            return "Running cost of a deleted asset";
        }

        if (action.Type != RuleActionType.AddTag)
        {
            return ActionName(action.Type);
        }

        if (action.ClassificationId is { } tagId && tagNames.TryGetValue(tagId, out string? tagName))
        {
            return $"Add tag {tagName}";
        }

        return "Add a deleted tag";
    }

    /// <summary>
    /// e.g. <c>Split off 50% Groceries for Sam</c>.
    /// </summary>
    /// <param name="action">The split part.</param>
    /// <param name="tagNames">The user's tags by id.</param>
    /// <param name="memberNames">The user's household members by id.</param>
    private static string DescribePart(RuleAction action, IReadOnlyDictionary<Guid, string> tagNames,
        IReadOnlyDictionary<Guid, string>? memberNames)
    {
        string tag = "untagged";

        if (action.ClassificationId is { } tagId)
        {
            tag = tagNames.GetValueOrDefault(tagId, "a deleted tag");
        }

        string part = $"Split off {Percent(action.Percent ?? 0)} {tag}";

        if (action.HouseholdMemberId is not { } memberId)
        {
            return part;
        }

        string? member = memberNames?.GetValueOrDefault(memberId);

        return $"{part} for {member ?? "someone in the household"}";
    }

    /// <summary>
    /// One line for the list its conditions joined by and or, then what it does.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="accountNames">The user's accounts by id.</param>
    /// <param name="tagNames">The user's tags by id.</param>
    /// <param name="billNames">The user's bills by id.</param>
    /// <param name="debtNames">The user's debts by id.</param>
    /// <param name="memberNames">The user's household members by id.</param>
    /// <param name="assetNames">The user's assets by id.</param>
    public static string Summary(Rule rule, IReadOnlyDictionary<Guid, string> accountNames,
        IReadOnlyDictionary<Guid, string> tagNames, IReadOnlyDictionary<Guid, string>? billNames = null,
        IReadOnlyDictionary<Guid, string>? debtNames = null, IReadOnlyDictionary<Guid, string>? memberNames = null,
        IReadOnlyDictionary<Guid, string>? assetNames = null)
    {
        string joiner = rule.MatchMode == RuleMatchMode.Any ? " or " : " and ";
        string conditions = string.Join(joiner, rule.Conditions.Select(x => Describe(x, accountNames)));

        if (rule.Actions.Count == 0)
        {
            return $"{conditions}, does nothing";
        }

        string actions = string.Join(", ",
            rule.Actions.Select(x => Describe(x, tagNames, billNames, debtNames, memberNames, assetNames)));

        return $"{conditions} → {actions}";
    }

    /// <summary>
    /// Why <paramref name="rule"/> can't do its job as it stands, null when it can.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="accountNames">The user's accounts by id.</param>
    public static string? Problem(Rule rule, IReadOnlyDictionary<Guid, string> accountNames)
    {
        if (rule.Actions.Count == 0)
        {
            return "Its tag was deleted, give it an action to turn it back on";
        }

        bool removedAccount = rule.Conditions.Any(x =>
            x.Field == RuleField.Account &&
            (!Guid.TryParse(x.Value, out Guid accountId) || !accountNames.ContainsKey(accountId)));

        if (removedAccount)
        {
            return "Looks at an account you no longer have, so it can't match";
        }

        return null;
    }

    /// <summary>
    /// What applying a rule would do to one transaction, e.g. <c>+ Shopping</c>, <c>− Food</c> or
    /// <c>Marked as a transfer</c>.
    /// </summary>
    /// <param name="change">What the rules would change on one transaction.</param>
    public static IEnumerable<string> Changes(RulePreviewChange change)
    {
        foreach (string tag in change.TagsAdded)
        {
            yield return $"+ {tag}";
        }

        foreach (string tag in change.TagsRemoved)
        {
            yield return $"− {tag}";
        }

        foreach (string classification in change.ClassificationsHidden)
        {
            yield return $"Hides {classification}";
        }

        foreach (string classification in change.ClassificationsShown)
        {
            yield return $"Shows {classification}";
        }

        if (change.TransferAfter != change.TransferBefore)
        {
            yield return TransferChange(change.TransferAfter);
        }

        if (change.BillAfter != change.BillBefore)
        {
            yield return BillChange(change.BillBefore, change.BillAfter);
        }

        if (change.DebtAfter != change.DebtBefore)
        {
            yield return DebtChange(change.DebtBefore, change.DebtAfter);
        }

        if (change.AssetAfter != change.AssetBefore || change.AssetKindAfter != change.AssetKindBefore)
        {
            yield return AssetChange(change);
        }

        if (change.SplitChanged)
        {
            yield return SplitChange(change.SplitAfter, change.Currency);
        }

        if (change.NoteAfter != change.NoteBefore)
        {
            yield return NoteChange(change.NoteAfter);
        }
    }

    /// <summary>
    /// e.g. <c>Split into £20.00 Groceries, £20.00 untagged for Sam</c>, or <c>Put back together</c>.
    /// </summary>
    /// <param name="after">The parts it would have, empty for none.</param>
    /// <param name="currency">The transaction's currency, which its parts are in.</param>
    private static string SplitChange(List<TransactionSplitPart> after, string currency)
    {
        if (after.Count == 0)
        {
            return "Put back together";
        }

        return $"Split into {string.Join(", ", after.Select(x => SplitText.PartText(x, currency)))}";
    }

    /// <summary>
    /// e.g. <c>Note "Weekly shop"</c>, or <c>Note taken off</c>.
    /// </summary>
    /// <param name="after">The note it would have, null for none.</param>
    private static string NoteChange(string? after)
    {
        if (after is null)
        {
            return "Note taken off";
        }

        return $"Note \"{after}\"";
    }

    /// <summary>
    /// e.g. <c>Pays Streaming</c>, or <c>Stops paying Streaming</c> when a rule takes the bill back.
    /// </summary>
    /// <param name="before">What it was, null for none.</param>
    /// <param name="after">What it is now, null for none.</param>
    private static string BillChange(string? before, string? after)
    {
        if (after is null)
        {
            return $"Stops paying {before}";
        }

        return $"Pays {after}";
    }

    /// <summary>
    /// e.g. <c>Pays off Car loan</c>, or <c>Stops paying off Car loan</c> when a rule takes the debt back.
    /// </summary>
    /// <param name="before">What it was, null for none.</param>
    /// <param name="after">What it is now, null for none.</param>
    private static string DebtChange(string? before, string? after)
    {
        if (after is null)
        {
            return $"Stops paying off {before}";
        }

        return $"Pays off {after}";
    }

    /// <summary>
    /// e.g. <c>Pays into Pension</c> or <c>Running cost of Car</c>, or <c>Stops paying into Pension</c> when a rule
    /// takes the asset back.
    /// </summary>
    /// <param name="change">The change.</param>
    private static string AssetChange(RulePreviewChange change)
    {
        if (change.AssetAfter is not { } after)
        {
            if (change.AssetKindBefore == AssetLinkKind.Cost)
            {
                return $"Stops being a running cost of {change.AssetBefore}";
            }

            return $"Stops paying into {change.AssetBefore}";
        }

        if (change.AssetKindAfter == AssetLinkKind.Cost)
        {
            return $"Running cost of {after}";
        }

        return $"Pays into {after}";
    }

    /// <summary>
    /// The rule that added <paramref name="tag"/> to <paramref name="transaction"/>, null when the user added it or it
    /// came from the bank.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tag">The tag.</param>
    public static string? TaggedBy(Transaction transaction, string tag) =>
        transaction.TagsFromRules.FirstOrDefault(x => x.Tag == tag)?.RuleName;

    /// <summary>
    /// e.g. <c>Shopping from your rule Groceries</c>, one line per tag a rule added.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static IEnumerable<string> TaggedByLines(Transaction transaction) =>
        transaction.TagsFromRules.Select(static x => $"{x.Tag} from your rule {x.RuleName}");

    /// <summary>
    /// <c>money in</c> for a credit, <c>money out</c> otherwise.
    /// </summary>
    /// <param name="value">The type as a condition stores it.</param>
    public static string TypeName(string value) =>
        string.Equals(value, "Credit", StringComparison.OrdinalIgnoreCase) ? "money in" : "money out";

    /// <summary>
    /// The transfer answer a preview would give, as a change.
    /// </summary>
    /// <param name="after">The answer, null when taken back.</param>
    private static string TransferChange(TransferState? after) => after switch
    {
        TransferState.Transfer => "Marked as a transfer",
        TransferState.NotATransfer => "Counts as income or spending",
        TransferState.NeedsReview => "Transfer to review",
        _ => "Transfer answer taken back"
    };

    /// <summary>
    /// A condition's amount as money, as it's written when it isn't one.
    /// </summary>
    /// <param name="value">The amount as stored.</param>
    private static string Amount(string? value)
    {
        if (decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount))
        {
            return CurrencyFormatter.Format(amount);
        }

        return value ?? string.Empty;
    }

    /// <summary>
    /// The account a condition names, or that it's been removed.
    /// </summary>
    /// <param name="value">The account's id as stored.</param>
    /// <param name="accountNames">The user's accounts by id.</param>
    private static string AccountName(string value, IReadOnlyDictionary<Guid, string> accountNames)
    {
        if (Guid.TryParse(value, out Guid accountId) && accountNames.TryGetValue(accountId, out string? name))
        {
            return name;
        }

        return "a removed account";
    }
}
