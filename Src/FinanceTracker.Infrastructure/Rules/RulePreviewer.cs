using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Places;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.Assets;
using ContractAssetLinkKind = FinanceTracker.Contracts.Assets.AssetLinkKind;
using DomainRule = FinanceTracker.Domain.Rules.Rule;

namespace FinanceTracker.Infrastructure.Rules;

/// <summary>
/// Works out what applying a rule to existing transactions would change by applying it to copies that are never saved,
/// so the preview runs exactly what <see cref="IRuleApplicationService.ApplyToExistingAsync"/> would.
/// </summary>
internal static class RulePreviewer
{
    /// <summary>
    /// What applying <paramref name="draft"/> would change, without saving anything.
    /// </summary>
    /// <param name="outcomeFor">What the rules that reach each transaction would do, the draft among them.</param>
    /// <param name="draft">The rule being previewed, only the transactions it reaches are looked at.</param>
    /// <param name="transactions">The user's transactions, untracked, as they're changed in place.</param>
    /// <param name="names">The user's tags, bills and debts by id, to say what changes by name.</param>
    /// <param name="describe">What the user is shown of a transaction, see <see cref="Sharing.PrivateTransfers"/>.
    /// </param>
    /// <param name="places">How each rule's owner names places.</param>
    /// <param name="now">The time now, in UTC.</param>
    public static RulePreview Preview(Func<BankTransaction, RuleOutcome> outcomeFor, DomainRule draft,
        IEnumerable<BankTransaction> transactions, RulePreviewNames names, Func<BankTransaction, string> describe,
        PlaceBook places, DateTime now)
    {
        List<RulePreviewChange> changes = [];
        int leftAlone = 0;

        foreach (BankTransaction transaction in transactions.Where(x => draft.Reaches(x, places)))
        {
            RuleOutcome outcome = outcomeFor(transaction);

            if (LeftAlone(transaction, outcome))
            {
                leftAlone++;
            }

            RulePreviewSnapshot before = RulePreviewSnapshot.Of(transaction);

            if (transaction.ApplyRules(outcome, now))
            {
                changes.Add(ToChange(transaction, before, names, describe(transaction)));
            }
        }

        return new RulePreview
        {
            Changed = changes.Count,
            LeftAlone = leftAlone,
            Changes = changes.OrderByDescending(static x => x.TransactionTime).ToList()
        };
    }

    /// <summary>
    /// Whether the user's own tags, split or note keep the rules from changing them as they'd like.
    /// </summary>
    /// <param name="transaction">The transaction, before the rules run.</param>
    /// <param name="outcome">What the rules would do.</param>
    private static bool LeftAlone(BankTransaction transaction, RuleOutcome outcome)
    {
        bool tagsKept = transaction.TagsSetByUser &&
                        (!transaction.RuleTags.ToHashSet().SetEquals(outcome.Tags) || outcome.Split is not null);

        bool noteKept = transaction.NoteSetByUser && outcome.Note is not null && transaction.Note != outcome.Note.Text;

        return tagsKept || noteKept;
    }

    /// <summary>
    /// What changed on a transaction, by name.
    /// </summary>
    /// <param name="transaction">The transaction, after the rules ran.</param>
    /// <param name="before">The transaction before.</param>
    /// <param name="names">The user's tags, bills and debts by id.</param>
    /// <param name="description">What the user is shown of it.</param>
    private static RulePreviewChange ToChange(BankTransaction transaction, RulePreviewSnapshot before,
        RulePreviewNames names, string description)
    {
        RulePreviewSnapshot after = RulePreviewSnapshot.Of(transaction);

        return new RulePreviewChange
        {
            TransactionId = transaction.Id,
            Description = description,
            Amount = transaction.Amount,
            Currency = transaction.Currency,
            TransactionTime = transaction.OccurredAt,
            TagsAdded = Names(after.Tags.Except(before.Tags), names.Tags),
            TagsRemoved = Names(before.Tags.Except(after.Tags), names.Tags),
            ClassificationsHidden = before.Visible.Except(after.Visible).Order().ToList(),
            ClassificationsShown = after.Visible.Except(before.Visible).Order().ToList(),
            TransferBefore = ToContract(before.Transfer),
            TransferAfter = ToContract(after.Transfer),
            BillBefore = NameOf(before.BillId, names.Bills),
            BillAfter = NameOf(after.BillId, names.Bills),
            DebtBefore = NameOf(before.DebtId, names.Debts),
            DebtAfter = NameOf(after.DebtId, names.Debts),
            AssetBefore = NameOf(before.AssetId, names.Assets),
            AssetAfter = NameOf(after.AssetId, names.Assets),
            AssetKindBefore = KindOf(before),
            AssetKindAfter = KindOf(after),
            SplitChanged = !before.Splits.SequenceEqual(after.Splits),
            SplitAfter = after.Splits.Select(x => ToContract(x, names)).ToList(),
            NoteBefore = before.Note,
            NoteAfter = after.Note
        };
    }

    /// <summary>
    /// A part of a split as the API sends it, with its tag's and person's names.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="names">The tags and household members by id.</param>
    private static TransactionSplitPart ToContract(TransactionSplit part, RulePreviewNames names) => new()
    {
        Amount = part.Amount,
        TagId = part.TagId,
        Tag = NameOf(part.TagId, names.Tags),
        HouseholdMemberId = part.HouseholdMemberId,
        HouseholdMember = NameOf(part.HouseholdMemberId, names.HouseholdMembers)
    };

    /// <summary>
    /// A bill's or debt's name, null for none.
    /// </summary>
    /// <param name="id">Its id, null for none.</param>
    /// <param name="names">The names, by id.</param>
    private static string? NameOf(Guid? id, IReadOnlyDictionary<Guid, string> names)
    {
        if (id is not { } value)
        {
            return null;
        }

        return names.GetValueOrDefault(value);
    }

    /// <summary>
    /// The tags' names, in order, those not found left out.
    /// </summary>
    /// <param name="tagIds">The tags.</param>
    /// <param name="tagNames">The tags' names, by id.</param>
    private static List<string> Names(IEnumerable<Guid> tagIds, IReadOnlyDictionary<Guid, string> tagNames) =>
        tagIds.Select(tagNames.GetValueOrDefault).OfType<string>().Order().ToList();

    /// <summary>
    /// A transfer answer as the API sends it, null for none.
    /// </summary>
    /// <param name="decision">The answer, null for none.</param>
    private static TransferState? ToContract(TransferDecision? decision)
    {
        if (decision is not { } value)
        {
            return null;
        }

        return RuleMapper.MapEnum<TransferDecision, TransferState>(value);
    }

    /// <summary>
    /// What a snapshot's asset link is, null without an asset.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    private static ContractAssetLinkKind? KindOf(RulePreviewSnapshot snapshot)
    {
        if (snapshot.AssetId is null || snapshot.AssetKind is not { } kind)
        {
            return null;
        }

        return AssetCosts.ToContract(kind);
    }
}
