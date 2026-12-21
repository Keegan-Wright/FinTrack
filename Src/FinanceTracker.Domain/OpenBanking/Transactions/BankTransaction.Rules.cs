using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// What the user's rules decide for it.
public sealed partial class BankTransaction
{
    /// <summary>
    /// Whether rule <paramref name="ruleId"/> added one of its tags, gave its transfer answer or said which bill,
    /// debt or asset it pays, so re-applying the rules here can take back what that rule no longer gives.
    /// </summary>
    /// <param name="ruleId">The rule to check.</param>
    public bool WasDecidedBy(Guid ruleId) =>
        _ruleTags.Exists(x => x.RuleId == ruleId) || Transfer?.RuleId == ruleId ||
        _hiddenClassifications.Exists(x => x.RuleId == ruleId) || BillPayment?.RuleId == ruleId ||
        DebtPayment?.RuleId == ruleId || AssetPayment?.RuleId == ruleId || SplitRuleId == ruleId ||
        NoteRuleId == ruleId || BelongingRuleId == ruleId;

    /// <summary>
    /// Records what the user's rules decided, from <see cref="RuleEvaluator.Evaluate"/>. Tags, a transfer answer, a
    /// bill, a debt, an asset, a split and a note a rule gave before but no longer does are removed, so editing or
    /// disabling a rule undoes what it did. Tags and splits are left alone once <see cref="TagsSetByUser"/>, the note
    /// once <see cref="NoteSetByUser"/>, and the user's transfer, bill, debt and asset decisions are never replaced.
    /// </summary>
    /// <param name="outcome">What the rules decided.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <returns>Whether anything changed.</returns>
    public bool ApplyRules(RuleOutcome outcome, DateTime decidedAt)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        // The split first, as a split transaction's tags are its parts'
        bool splitChanged = ApplyRuleSplit(outcome.Split);
        bool tagsChanged = ApplyRuleTags(outcome.Tags);
        bool noteChanged = ApplyRuleNote(outcome.Note);
        bool transferChanged = ApplyRuleTransfer(outcome.Transfer, decidedAt);
        bool hiddenChanged = ApplyRuleHiding(outcome.HiddenClassifications);
        bool billChanged = ApplyRuleBill(outcome.Bill, decidedAt);
        bool debtChanged = ApplyRuleDebt(outcome.Debt, decidedAt);
        bool assetChanged = ApplyRuleAsset(outcome.Asset, decidedAt);
        bool belongingChanged = ApplyRuleBelonging(outcome.Belonging);

        return splitChanged || tagsChanged || noteChanged || transferChanged || hiddenChanged || billChanged ||
               debtChanged || assetChanged || belongingChanged;
    }

    /// <summary>
    /// Splits it as the rules say, or takes back a rule's earlier split when they no longer say or it can't be made at
    /// this amount. Left alone once the user has set its tags or split it.
    /// </summary>
    /// <param name="split">How the rules split it, null for not at all.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleSplit(RuleSplit? split)
    {
        if (TagsSetByUser)
        {
            return false;
        }

        List<TransactionSplit>? parts = split is null ? null : PartsOf(split);

        if (parts is null)
        {
            if (SplitRuleId is null)
            {
                return false;
            }

            ClearSplit();

            return true;
        }

        if (SplitRuleId == split!.RuleId && _splits.SequenceEqual(parts))
        {
            return false;
        }

        _splits.Clear();
        _splits.AddRange(parts);
        SplitRuleId = split.RuleId;
        _customClassificationIds.Clear();
        _customClassificationIds.AddRange(parts.Select(static x => x.TagId).OfType<Guid>().Distinct());
        _ruleTags.Clear();

        return true;
    }

    /// <summary>
    /// The parts a rule's split makes of the amount, each rounded to the penny with the last taking what's left. Null
    /// when a part would come to nothing.
    /// </summary>
    /// <param name="split">How the rule splits it.</param>
    private List<TransactionSplit>? PartsOf(RuleSplit split)
    {
        List<TransactionSplit> parts = [];
        decimal left = Amount;

        for (int i = 0; i < split.Parts.Count; i++)
        {
            RuleSplitShare share = split.Parts[i];
            decimal amount = left;

            if (i < split.Parts.Count - 1)
            {
                amount = Math.Round(Amount * share.Percent / 100, 2, MidpointRounding.AwayFromZero);
            }

            if (amount == 0 || Math.Sign(amount) != Math.Sign(Amount))
            {
                return null;
            }

            left -= amount;
            parts.Add(new TransactionSplit(amount, share.TagId, null, share.HouseholdMemberId));
        }

        return parts;
    }

    /// <summary>
    /// Gives it the rules' note, or takes back a rule's earlier note when they no longer give one. Left alone once the
    /// user has written or cleared its note.
    /// </summary>
    /// <param name="note">The rules' note, null for none.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleNote(RuleNote? note)
    {
        if (NoteSetByUser)
        {
            return false;
        }

        if (note is null)
        {
            if (NoteRuleId is null)
            {
                return false;
            }

            Note = null;
            NoteRuleId = null;

            return true;
        }

        if (Note == note.Text && NoteRuleId == note.RuleId)
        {
            return false;
        }

        Note = note.Text;
        NoteRuleId = note.RuleId;

        return true;
    }

    /// <summary>
    /// Records the debt the rules say it pays off, or takes back a rule's earlier answer when they no longer say.
    /// </summary>
    /// <param name="debt">The debt the rules say it pays off, null for none.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleDebt(RuleDebt? debt, DateTime decidedAt)
    {
        if (debt is null)
        {
            // Only a rule's own answer is taken back, the user's stays
            if (DebtPayment?.Source != DecisionSource.Rule)
            {
                return false;
            }

            DebtPayment = null;

            return true;
        }

        if (DebtPayment?.Source == DecisionSource.User)
        {
            return false;
        }

        DebtPayment payment = DebtPayment.FromRule(debt.DebtId, debt.RuleId, decidedAt);

        if (payment.IsSameAs(DebtPayment))
        {
            return false;
        }

        DebtPayment = payment;

        return true;
    }

    /// <summary>
    /// Records the asset the rules say it's paid into, or takes back a rule's earlier answer when they no longer say.
    /// </summary>
    /// <param name="asset">The asset the rules say, null for none.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleAsset(RuleAsset? asset, DateTime decidedAt)
    {
        if (asset is null)
        {
            // Only a rule's own answer is taken back, the user's stays
            if (AssetPayment?.Source != DecisionSource.Rule)
            {
                return false;
            }

            AssetPayment = null;

            return true;
        }

        if (AssetPayment?.Source == DecisionSource.User)
        {
            return false;
        }

        AssetPayment payment = AssetPayment.FromRule(asset.AssetId, asset.RuleId, decidedAt, asset.Kind);

        if (payment.IsSameAs(AssetPayment))
        {
            return false;
        }

        AssetPayment = payment;

        return true;
    }

    /// <summary>
    /// Records the bill the rules say it pays, or takes back a rule's earlier answer when they no longer say.
    /// </summary>
    /// <param name="bill">The bill the rules say it pays, null for none.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleBill(RuleBill? bill, DateTime decidedAt)
    {
        if (bill is null)
        {
            // Only a rule's own answer is taken back, the matcher's and the user's stay
            if (BillPayment?.Source != DecisionSource.Rule)
            {
                return false;
            }

            BillPayment = null;

            return true;
        }

        BillPayment payment = BillPayment.FromRule(bill.BillId, bill.RuleId, decidedAt);

        if (payment.IsSameAs(BillPayment))
        {
            return false;
        }

        return DecideBillPayment(payment);
    }

    /// <summary>
    /// Hides what the rules hide that this transaction has, and shows again what they no longer hide. The user's own
    /// hiding is left as it is.
    /// </summary>
    /// <param name="hidden">What the rules hide, each with the rule that hid it.</param>
    private bool ApplyRuleHiding(IReadOnlyList<HiddenClassification> hidden)
    {
        List<HiddenClassification> wanted = [];

        foreach (HiddenClassification rule in hidden)
        {
            string? bankClassification = BankClassification(rule.Classification);

            if (bankClassification is not null && FindHidden(bankClassification) is not { HiddenByUser: true })
            {
                wanted.Add(rule with { Classification = bankClassification });
            }
        }

        List<HiddenClassification> current = _hiddenClassifications.Where(static x => !x.HiddenByUser).ToList();

        if (current.ToHashSet().SetEquals(wanted))
        {
            return false;
        }

        _hiddenClassifications.RemoveAll(static x => !x.HiddenByUser);
        _hiddenClassifications.AddRange(wanted);

        return true;
    }

    /// <summary>
    /// Replaces the tags rules added with <paramref name="tags"/>. Left alone once the user has set its tags.
    /// </summary>
    /// <param name="tags">The tags the rules add, each with the rule that added it.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleTags(IReadOnlyList<RuleTag> tags)
    {
        // A rule's split has its parts' tags rather than the whole's
        if (TagsSetByUser || IsSplit || _ruleTags.ToHashSet().SetEquals(tags))
        {
            return false;
        }

        foreach (RuleTag previous in _ruleTags)
        {
            _customClassificationIds.Remove(previous.ClassificationId);
        }

        _ruleTags.Clear();

        foreach (RuleTag tag in tags)
        {
            if (!_customClassificationIds.Contains(tag.ClassificationId))
            {
                _customClassificationIds.Add(tag.ClassificationId);
            }

            _ruleTags.Add(tag);
        }

        return true;
    }

    /// <summary>
    /// Records the rules' transfer answer, or takes back a rule's earlier answer when they no longer give one.
    /// </summary>
    /// <param name="transfer">The rules' transfer answer, null for none.</param>
    /// <param name="decidedAt">When they decided.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleTransfer(RuleTransfer? transfer, DateTime decidedAt)
    {
        if (transfer is null)
        {
            // Only a rule's own answer is taken back, the matcher's and the user's stay
            if (Transfer?.Source != DecisionSource.Rule)
            {
                return false;
            }

            Transfer = null;

            return true;
        }

        TransferInfo decision = TransferInfo.FromRule(transfer.Decision, transfer.RuleId, decidedAt);

        if (decision.IsSameAs(Transfer))
        {
            return false;
        }

        return DecideTransfer(decision);
    }

    /// <summary>
    /// Records who the rules say it belongs to, or takes back a rule's earlier answer when they no longer say. Left
    /// alone once the user has said.
    /// </summary>
    /// <param name="belonging">Who the rules say, null for no one.</param>
    /// <returns>Whether it changed.</returns>
    private bool ApplyRuleBelonging(RuleBelonging? belonging)
    {
        if (BelongingSetByUser)
        {
            return false;
        }

        if (belonging is null)
        {
            if (BelongingRuleId is null)
            {
                return false;
            }

            BelongsToHouseholdMemberId = null;
            BelongingRuleId = null;

            return true;
        }

        if (BelongsToHouseholdMemberId == belonging.HouseholdMemberId && BelongingRuleId == belonging.RuleId)
        {
            return false;
        }

        BelongsToHouseholdMemberId = belonging.HouseholdMemberId;
        BelongingRuleId = belonging.RuleId;

        return true;
    }
}
