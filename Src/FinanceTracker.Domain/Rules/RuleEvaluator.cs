using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Domain.Rules;

/// <summary>
/// Runs the rules that reach a transaction over it. Its owner's, and those of anyone they let change its account.
/// The owner's run first, then each other person's, by person so it's always the same way. Each person's enabled rules
/// run in their <see cref="Rule.Order"/>, each matching rule's actions stacking
/// <list type="bullet">
/// <item>Tags from every matching rule are added, each credited to the first rule that added it.</item>
/// <item>The transfer answer has one value, so the first matching rule to give one wins. The same for the bill it
/// pays, how it's split and its note.</item>
/// <item>A split is only taken when it can be made. Not while pending, and parts for a household member only on the
/// owner's own money out from their own rule. A later rule's split can be taken instead.</item>
/// <item>A matching rule with <see cref="Rule.StopProcessing"/> ends its owner's run. Another person's rules still
/// run, it isn't theirs to stop.</item>
/// </list>
/// </summary>
/// <remarks>
/// Running again gives the same result, and what a rule no longer does is undone, see
/// <see cref="BankTransaction.ApplyRules"/>. The user's own decisions are never overridden.
/// </remarks>
public static class RuleEvaluator
{
    /// <summary>
    /// What <paramref name="rules"/> would do to <paramref name="transaction"/>, without changing it.
    /// </summary>
    /// <param name="rules">The rules that reach it, which the caller works out. The owner's, and those of anyone
    /// allowed to change its account.</param>
    /// <param name="transaction">The transaction to check.</param>
    /// <param name="places">How everyone names places, for rules that look at the place. As the bank does when not
    /// given.</param>
    public static RuleOutcome Evaluate(IEnumerable<Rule> rules, BankTransaction transaction,
        PlaceBook? places = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(transaction);

        List<RuleTag> tags = [];
        List<HiddenClassification> hidden = [];
        RuleTransfer? transfer = null;
        RuleBill? bill = null;
        RuleDebt? debt = null;
        RuleAsset? asset = null;
        RuleSplit? split = null;
        RuleNote? note = null;
        RuleBelonging? belonging = null;
        List<Guid> matched = [];

        // The owner's first, then each other person's. By id after order so rules sharing a position always run the
        // same way
        Guid ownerId = transaction.UserId;

        IEnumerable<IGrouping<Guid, Rule>> byPerson = rules
            .Where(static x => x.IsEnabled)
            .GroupBy(static x => x.UserId)
            .OrderBy(x => x.Key != ownerId)
            .ThenBy(static x => x.Key);

        foreach (IGrouping<Guid, Rule> person in byPerson)
        {
            foreach (Rule rule in person.OrderBy(static x => x.Order).ThenBy(static x => x.Id))
            {
                if (!rule.Matches(transaction, places))
                {
                    continue;
                }

                matched.Add(rule.Id);
                Collect(rule, tags, hidden, ref transfer, ref bill, ref debt, ref asset);
                split ??= SplitFrom(rule, transaction);
                note ??= NoteFrom(rule);
                belonging ??= BelongingFrom(rule, ownerId);

                if (rule.StopProcessing)
                {
                    break;
                }
            }
        }

        return new RuleOutcome(tags, transfer, hidden, bill, debt)
        {
            MatchedRuleIds = matched,
            Asset = asset,
            Split = split,
            Note = note,
            Belonging = belonging
        };
    }

    /// <summary>
    /// Who <paramref name="rule"/> says the transaction belongs to, null when it doesn't say. Only the owner's own
    /// rules can, as the member is one of the owner's household.
    /// </summary>
    /// <param name="rule">The matching rule.</param>
    /// <param name="ownerId">Who owns the transaction.</param>
    private static RuleBelonging? BelongingFrom(Rule rule, Guid ownerId)
    {
        if (rule.UserId != ownerId)
        {
            return null;
        }

        RuleAction? action = rule.Actions.FirstOrDefault(static x => x.Type == RuleActionType.BelongTo);

        if (action?.HouseholdMemberId is not { } memberId)
        {
            return null;
        }

        return new RuleBelonging(memberId, rule.Id);
    }

    /// <summary>
    /// How <paramref name="rule"/> splits <paramref name="transaction"/>, null when it doesn't or can't.
    /// </summary>
    /// <param name="rule">The matching rule.</param>
    /// <param name="transaction">The transaction.</param>
    private static RuleSplit? SplitFrom(Rule rule, BankTransaction transaction)
    {
        if (rule.SplitShares() is not { } shares || transaction.IsPending)
        {
            return null;
        }

        // Only the owner's own payments are shared with their household, as when splitting by hand
        bool forSomeone = shares.Any(static x => x.HouseholdMemberId is not null);

        if (forSomeone && (transaction.Amount >= 0 || rule.UserId != transaction.UserId))
        {
            return null;
        }

        return new RuleSplit(shares, rule.Id);
    }

    /// <summary>
    /// The note <paramref name="rule"/> gives, null when it gives none.
    /// </summary>
    /// <param name="rule">The matching rule.</param>
    private static RuleNote? NoteFrom(Rule rule)
    {
        RuleAction? action = rule.Actions.FirstOrDefault(static x => x.Type == RuleActionType.AddNote);

        if (action?.Note is not { } text)
        {
            return null;
        }

        return new RuleNote(text, rule.Id);
    }

    /// <summary>
    /// Runs <paramref name="rules"/> over <paramref name="transaction"/> and records the outcome on it.
    /// </summary>
    /// <param name="rules">The rules that reach it.</param>
    /// <param name="transaction">The transaction to apply them to.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <param name="places">How everyone names places, as the bank does when not given.</param>
    /// <returns>Whether the transaction changed.</returns>
    /// <exception cref="InvalidOperationException">A rule belongs to another user.</exception>
    public static bool Apply(IEnumerable<Rule> rules, BankTransaction transaction, DateTime decidedAt,
        PlaceBook? places = null)
    {
        RuleOutcome outcome = Evaluate(rules, transaction, places);

        return transaction.ApplyRules(outcome, decidedAt);
    }

    /// <summary>
    /// Adds what a matching <paramref name="rule"/> does to what's been collected so far.
    /// </summary>
    /// <param name="rule">The rule that matched.</param>
    /// <param name="tags">The tags so far.</param>
    /// <param name="hidden">The bank classifications hidden so far.</param>
    /// <param name="transfer">The transfer answer so far.</param>
    /// <param name="bill">The bill so far.</param>
    /// <param name="debt">The debt so far.</param>
    /// <param name="asset">The asset so far.</param>
    private static void Collect(Rule rule, List<RuleTag> tags, List<HiddenClassification> hidden,
        ref RuleTransfer? transfer, ref RuleBill? bill, ref RuleDebt? debt, ref RuleAsset? asset)
    {
        foreach (RuleAction action in rule.Actions)
        {
            switch (action.Type)
            {
                case RuleActionType.AddTag:
                    AddTag(tags, action.ClassificationId!.Value, rule.Id);
                    break;
                case RuleActionType.HideClassification:
                    Hide(hidden, action.BankClassification!, rule.Id);
                    break;
                case RuleActionType.PayBill:
                    bill ??= new RuleBill(action.BillId!.Value, rule.Id);
                    break;
                case RuleActionType.PayDebt:
                    debt ??= new RuleDebt(action.DebtId!.Value, rule.Id);
                    break;
                case RuleActionType.PayIntoAsset:
                    asset ??= new RuleAsset(action.AssetId!.Value, rule.Id);
                    break;
                case RuleActionType.AssetCost:
                    asset ??= new RuleAsset(action.AssetId!.Value, rule.Id, AssetLinkKind.Cost);
                    break;
                case RuleActionType.SplitPart:
                case RuleActionType.AddNote:
                case RuleActionType.BelongTo:
                    // Taken for the whole rule, see SplitFrom, NoteFrom and BelongingFrom
                    break;
                default:
                    transfer ??= new RuleTransfer(ToDecision(action.Type), rule.Id);
                    break;
            }
        }
    }

    /// <summary>
    /// Adds a tag unless an earlier rule added it already.
    /// </summary>
    /// <param name="tags">The tags so far.</param>
    /// <param name="classificationId">The tag to add.</param>
    /// <param name="ruleId">The rule adding it.</param>
    private static void AddTag(List<RuleTag> tags, Guid classificationId, Guid ruleId)
    {
        if (tags.Any(x => x.ClassificationId == classificationId))
        {
            return;
        }

        tags.Add(new RuleTag(classificationId, ruleId));
    }

    /// <summary>
    /// Hides a bank classification unless an earlier rule hid it already, in any case.
    /// </summary>
    /// <param name="hidden">The bank classifications hidden so far.</param>
    /// <param name="classification">The bank classification to hide.</param>
    /// <param name="ruleId">The rule hiding it.</param>
    private static void Hide(List<HiddenClassification> hidden, string classification, Guid ruleId)
    {
        if (hidden.Exists(x => string.Equals(x.Classification, classification, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        hidden.Add(new HiddenClassification(classification, ruleId));
    }

    /// <summary>
    /// The transfer answer a transfer action gives.
    /// </summary>
    /// <param name="type">The action's type.</param>
    private static TransferDecision ToDecision(RuleActionType type)
    {
        if (type == RuleActionType.MarkAsTransfer)
        {
            return TransferDecision.Transfer;
        }

        return TransferDecision.NotATransfer;
    }
}
