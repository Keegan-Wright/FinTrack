using FinanceTracker.Contracts.Rules;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using DomainRule = FinanceTracker.Domain.Rules.Rule;
using DomainRuleAction = FinanceTracker.Domain.Rules.RuleAction;
using DomainRuleActionType = FinanceTracker.Domain.Rules.RuleActionType;
using DomainRuleCondition = FinanceTracker.Domain.Rules.RuleCondition;
using DomainRuleField = FinanceTracker.Domain.Rules.RuleField;
using DomainRuleMatchMode = FinanceTracker.Domain.Rules.RuleMatchMode;
using DomainRuleOperator = FinanceTracker.Domain.Rules.RuleOperator;

namespace FinanceTracker.Infrastructure.Rules;

/// <summary>
/// Between the domain's rules and their contracts.
/// </summary>
internal static class RuleMapper
{
    public static Rule ToContract(DomainRule rule) => new()
    {
        Id = rule.Id,
        Name = rule.Name,
        Order = rule.Order,
        IsEnabled = rule.IsEnabled,
        MatchMode = MapEnum<DomainRuleMatchMode, RuleMatchMode>(rule.MatchMode),
        StopProcessing = rule.StopProcessing,
        Conditions = rule.Conditions.Select(ToContract).ToList(),
        Actions = rule.Actions.Select(ToContract).ToList()
    };

    public static DomainRuleMatchMode ToDomain(RuleMatchMode matchMode) =>
        MapEnum<RuleMatchMode, DomainRuleMatchMode>(matchMode);

    /// <summary>
    /// A blank second value, as a form sends it, is no second value.
    /// </summary>
    /// <param name="condition">The condition.</param>
    public static DomainRuleCondition ToDomain(RuleCondition condition)
    {
        string? secondValue = string.IsNullOrWhiteSpace(condition.SecondValue) ? null : condition.SecondValue;

        return new DomainRuleCondition(MapEnum<RuleField, DomainRuleField>(condition.Field),
            MapEnum<RuleOperator, DomainRuleOperator>(condition.Operator), condition.Value, secondValue,
            condition.IgnoreCase);
    }

    /// <summary>
    /// A blank bank classification or note, as a form sends it, is none.
    /// </summary>
    /// <param name="action">The action.</param>
    public static DomainRuleAction ToDomain(RuleAction action) =>
        new(MapEnum<RuleActionType, DomainRuleActionType>(action.Type), action.ClassificationId,
            Trimmed(action.BankClassification), action.BillId, action.DebtId, action.Percent,
            action.HouseholdMemberId, Trimmed(action.Note), action.AssetId);

    /// <summary>
    /// Text trimmed, null when it's blank.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string? Trimmed(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Trim();
    }

    /// <summary>
    /// A rule to start from that matches <paramref name="transaction"/> its merchant, or the description when the
    /// bank sent none, adding the user's tags on it, hiding the bank classifications they hid and giving their transfer
    /// answer. A split one is split the same way, by percentages. Without any of those it adds a tag the user still has
    /// to choose.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tagIds">The user's tags, so only theirs are added.</param>
    public static SaveRule DraftFrom(BankTransaction transaction, IReadOnlySet<Guid> tagIds)
    {
        string? merchant = FirstNonBlank(transaction.Metadata.MerchantName,
            transaction.Metadata.CounterPartyPreferredName);

        RuleCondition condition = new() { Field = RuleField.Counterparty, Operator = RuleOperator.Contains };

        if (merchant is null)
        {
            condition.Field = RuleField.Description;
            condition.Value = transaction.Description;
        }
        else
        {
            condition.Value = merchant;
        }

        List<RuleAction> actions = SplitAsPercentages(transaction, tagIds);

        if (actions.Count == 0)
        {
            actions = transaction.CustomClassificationIds
                .Where(tagIds.Contains)
                .Select(static x => new RuleAction { Type = RuleActionType.AddTag, ClassificationId = x })
                .ToList();
        }

        actions.AddRange(transaction.HiddenClassifications
            .Where(static x => x.HiddenByUser)
            .Select(static x => new RuleAction
            {
                Type = RuleActionType.HideClassification,
                BankClassification = x.Classification
            }));

        if (UsersTransferAction(transaction.Transfer) is { } transferAction)
        {
            actions.Add(new RuleAction { Type = transferAction });
        }

        if (actions.Count == 0)
        {
            actions.Add(new RuleAction { Type = RuleActionType.AddTag });
        }

        return new SaveRule
        {
            Name = merchant ?? transaction.Description,
            Conditions = [condition],
            Actions = actions
        };
    }

    /// <summary>
    /// The transaction's split as parts by percentage, each rounded to two places with the last taking what's left,
    /// keeping only the user's own tags. Its own household members, as only the owner's rules share with them. Empty
    /// when it isn't split, or two parts would end up the same.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tagIds">The user's tags.</param>
    private static List<RuleAction> SplitAsPercentages(BankTransaction transaction, IReadOnlySet<Guid> tagIds)
    {
        if (!transaction.IsSplit)
        {
            return [];
        }

        List<RuleAction> parts = [];
        decimal left = 100;

        for (int i = 0; i < transaction.Splits.Count; i++)
        {
            TransactionSplit split = transaction.Splits[i];
            decimal percent = left;

            if (i < transaction.Splits.Count - 1)
            {
                percent = Math.Round(split.Amount / transaction.Amount * 100, 2, MidpointRounding.AwayFromZero);
            }

            left -= percent;

            parts.Add(new RuleAction
            {
                Type = RuleActionType.SplitPart,
                Percent = percent,
                ClassificationId = OwnTag(split.TagId, tagIds),
                HouseholdMemberId = split.HouseholdMemberId
            });
        }

        int distinct = parts.Select(static x => (x.ClassificationId, x.HouseholdMemberId)).Distinct().Count();

        if (distinct != parts.Count || parts.Exists(static x => x.Percent is not (> 0 and < 100)))
        {
            return [];
        }

        return parts;
    }

    /// <summary>
    /// The tag when it's one of the user's own, null otherwise.
    /// </summary>
    /// <param name="tagId">The tag, null for none.</param>
    /// <param name="tagIds">The user's tags.</param>
    private static Guid? OwnTag(Guid? tagId, IReadOnlySet<Guid> tagIds)
    {
        if (tagId is { } id && tagIds.Contains(id))
        {
            return id;
        }

        return null;
    }

    public static TTo MapEnum<TFrom, TTo>(TFrom value) where TFrom : struct, Enum where TTo : struct, Enum =>
        Enum.Parse<TTo>(value.ToString());

    /// <summary>
    /// The first value that isn't blank, trimmed, null when they all are.
    /// </summary>
    /// <param name="values">The values.</param>
    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(static x => !string.IsNullOrWhiteSpace(x))?.Trim();

    /// <summary>
    /// The user's own answer as an action, null when they haven't decided or it's for review.
    /// </summary>
    /// <param name="transfer">The transfer, null when nothing's decided.</param>
    private static RuleActionType? UsersTransferAction(TransferInfo? transfer)
    {
        if (transfer is not { Source: DecisionSource.User })
        {
            return null;
        }

        return transfer.Decision switch
        {
            TransferDecision.Transfer => RuleActionType.MarkAsTransfer,
            TransferDecision.NotATransfer => RuleActionType.MarkNotATransfer,
            _ => null
        };
    }

    /// <summary>
    /// A condition as the API sends it.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private static RuleCondition ToContract(DomainRuleCondition condition) => new()
    {
        Field = MapEnum<DomainRuleField, RuleField>(condition.Field),
        Operator = MapEnum<DomainRuleOperator, RuleOperator>(condition.Operator),
        Value = condition.Value,
        SecondValue = condition.SecondValue,
        IgnoreCase = condition.IgnoreCase
    };

    /// <summary>
    /// An action as the API sends it.
    /// </summary>
    /// <param name="action">The action.</param>
    private static RuleAction ToContract(DomainRuleAction action) => new()
    {
        Type = MapEnum<DomainRuleActionType, RuleActionType>(action.Type),
        ClassificationId = action.ClassificationId,
        BankClassification = action.BankClassification,
        BillId = action.BillId,
        DebtId = action.DebtId,
        Percent = action.Percent,
        HouseholdMemberId = action.HouseholdMemberId,
        Note = action.Note,
        AssetId = action.AssetId
    };
}
