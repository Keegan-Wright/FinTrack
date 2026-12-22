using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Rules;

/// <summary>
/// Something a <see cref="Rule"/> does to each transaction it matches.
/// </summary>
/// <param name="Type">What it does.</param>
/// <param name="ClassificationId">The tag <see cref="RuleActionType.AddTag"/> adds, null for the other types.</param>
/// <param name="BankClassification">The bank's classification <see cref="RuleActionType.HideClassification"/> hides,
/// null for the other types.</param>
/// <param name="BillId">The bill <see cref="RuleActionType.PayBill"/> says it pays, null for the other types.</param>
/// <param name="DebtId">The debt <see cref="RuleActionType.PayDebt"/> says it pays off, null for the other types.
/// </param>
/// <param name="Percent">How much of the transaction a <see cref="RuleActionType.SplitPart"/> is, null for the other
/// types. Its <paramref name="ClassificationId"/> is the tag the part counts under, null to leave it untagged.</param>
/// <param name="HouseholdMemberId">The household member a <see cref="RuleActionType.SplitPart"/> is for, who owes it
/// back, null when it's the owner's own. The member <see cref="RuleActionType.BelongTo"/> says it belongs to. Null for
/// the other types.</param>
/// <param name="Note">The note <see cref="RuleActionType.AddNote"/> gives, null for the other types.</param>
/// <param name="AssetId">The asset <see cref="RuleActionType.PayIntoAsset"/> says it's paid into, null for the other
/// types.</param>
public sealed record RuleAction(
    RuleActionType Type,
    Guid? ClassificationId,
    string? BankClassification = null,
    Guid? BillId = null,
    Guid? DebtId = null,
    decimal? Percent = null,
    Guid? HouseholdMemberId = null,
    string? Note = null,
    Guid? AssetId = null)
{
    /// <summary>
    /// The longest note a rule can give, as long as a transaction's own.
    /// </summary>
    public const int MaxNoteLength = BankTransaction.MaxNoteLength;

    /// <summary>
    /// Adds <paramref name="classification"/> to the transaction.
    /// </summary>
    /// <param name="classification">The tag to add.</param>
    public static RuleAction AddTag(CustomClassification classification)
    {
        ArgumentNullException.ThrowIfNull(classification);

        return new RuleAction(RuleActionType.AddTag, classification.Id);
    }

    /// <summary>
    /// Says the transaction is a transfer between the user's own accounts.
    /// </summary>
    public static RuleAction MarkAsTransfer() => new(RuleActionType.MarkAsTransfer, null);

    /// <summary>
    /// Says the transaction isn't a transfer, so it counts as income or spending.
    /// </summary>
    public static RuleAction MarkNotATransfer() => new(RuleActionType.MarkNotATransfer, null);

    /// <param name="bankClassification">As the bank sends it, matched in any case.</param>
    public static RuleAction HideClassification(string bankClassification)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bankClassification);

        return new RuleAction(RuleActionType.HideClassification, null, bankClassification.Trim());
    }

    /// <summary>
    /// Says the transaction pays <paramref name="bill"/>.
    /// </summary>
    /// <param name="bill">The bill it pays.</param>
    public static RuleAction PayBill(Bill bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        return new RuleAction(RuleActionType.PayBill, null, null, bill.Id);
    }

    /// <summary>
    /// Says the transaction pays off <paramref name="debt"/>.
    /// </summary>
    /// <param name="debt">The debt it pays off.</param>
    public static RuleAction PayDebt(Debt debt)
    {
        ArgumentNullException.ThrowIfNull(debt);

        return new RuleAction(RuleActionType.PayDebt, null, null, null, debt.Id);
    }

    /// <summary>
    /// Says the transaction is money paid into <paramref name="asset"/>, or taken out of it.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static RuleAction PayIntoAsset(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        return new RuleAction(RuleActionType.PayIntoAsset, null, AssetId: asset.Id);
    }

    /// <summary>
    /// Says the transaction is a cost of owning <paramref name="asset"/>.
    /// </summary>
    /// <param name="asset">The asset.</param>
    public static RuleAction AssetCost(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        return new RuleAction(RuleActionType.AssetCost, null, AssetId: asset.Id);
    }

    /// <summary>
    /// Whether it says which asset the transaction is for, paid into or a cost of.
    /// </summary>
    public bool IsForAsset => Type is RuleActionType.PayIntoAsset or RuleActionType.AssetCost;

    /// <summary>
    /// Says the transaction belongs to <paramref name="householdMemberId"/>.
    /// </summary>
    /// <param name="householdMemberId">One of the owner's household members.</param>
    public static RuleAction BelongTo(Guid householdMemberId)
    {
        if (householdMemberId == Guid.Empty)
        {
            throw new ArgumentException("A household member is needed.", nameof(householdMemberId));
        }

        return new RuleAction(RuleActionType.BelongTo, null, HouseholdMemberId: householdMemberId);
    }

    /// <summary>
    /// One part of splitting the transaction by percentages.
    /// </summary>
    /// <param name="percent">How much of it the part is, over 0 and under 100.</param>
    /// <param name="tagId">The tag the part counts under, null to leave it untagged.</param>
    /// <param name="householdMemberId">The household member it's for, null when it's the owner's own.</param>
    public static RuleAction SplitPart(decimal percent, Guid? tagId = null, Guid? householdMemberId = null)
    {
        if (percent is <= 0 or >= 100)
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "A part is over 0% and under 100%.");
        }

        return new RuleAction(RuleActionType.SplitPart, tagId, Percent: percent, HouseholdMemberId: householdMemberId);
    }

    /// <summary>
    /// Gives the transaction a note.
    /// </summary>
    /// <param name="note">The note, trimmed.</param>
    public static RuleAction AddNote(string note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        string trimmed = note.Trim();

        if (trimmed.Length > MaxNoteLength)
        {
            throw new ArgumentException($"A note is at most {MaxNoteLength} characters.", nameof(note));
        }

        return new RuleAction(RuleActionType.AddNote, null, Note: trimmed);
    }

    /// <summary>
    /// Whether this decides the transfer answer, which only one action on a rule can.
    /// </summary>
    public bool DecidesTransfer => Type is RuleActionType.MarkAsTransfer or RuleActionType.MarkNotATransfer;
}
