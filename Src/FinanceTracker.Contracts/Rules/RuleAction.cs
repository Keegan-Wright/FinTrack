using System.ComponentModel;

namespace FinanceTracker.Contracts.Rules;

/// <summary>
/// Something a rule does to each transaction it matches.
/// </summary>
public class RuleAction
{
    /// <summary>
    /// What it does.
    /// </summary>
    [Description("What the action does")]
    public RuleActionType Type { get; set; }

    /// <summary>
    /// The longest note <see cref="RuleActionType.AddNote"/> gives.
    /// </summary>
    public const int MaxNoteLength = Transactions.ChangeTransactionNote.MaxNoteLength;

    /// <summary>
    /// The tag <see cref="RuleActionType.AddTag"/> adds, or a <see cref="RuleActionType.SplitPart"/> counts under,
    /// null for the other types and an untagged part.
    /// </summary>
    [Description("The tag to add, for add tag, or the part's tag for a split part, null for an untagged part")]
    public Guid? ClassificationId { get; set; }

    /// <summary>
    /// The bank's classification <see cref="RuleActionType.HideClassification"/> hides, as the bank sends it, null
    /// for the other types.
    /// </summary>
    [Description("The bank's classification to hide, for hide only")]
    public string? BankClassification { get; set; }

    /// <summary>
    /// The bill <see cref="RuleActionType.PayBill"/> says it pays, null for the other types.
    /// </summary>
    [Description("The bill it pays, for pay bill only")]
    public Guid? BillId { get; set; }

    /// <summary>
    /// The debt <see cref="RuleActionType.PayDebt"/> says it pays off, null for the other types.
    /// </summary>
    [Description("The debt it pays off, for pay debt only")]
    public Guid? DebtId { get; set; }

    /// <summary>
    /// How much of the transaction a <see cref="RuleActionType.SplitPart"/> is, null for the other types.
    /// </summary>
    [Description("The percentage of the transaction, for a split part only, a rule's parts adding up to 100")]
    public decimal? Percent { get; set; }

    /// <summary>
    /// The household member a <see cref="RuleActionType.SplitPart"/> is for, who owes it back, null when it's the
    /// owner's own. The member <see cref="RuleActionType.BelongTo"/> says it belongs to. Null for the other types.
    /// </summary>
    [Description("The household member a split part is for, null for the owner's own, or who it belongs to")]
    public Guid? HouseholdMemberId { get; set; }

    /// <summary>
    /// The note <see cref="RuleActionType.AddNote"/> gives, null for the other types.
    /// </summary>
    [Description("The note to give, for add note only")]
    public string? Note { get; set; }

    /// <summary>
    /// The asset <see cref="RuleActionType.PayIntoAsset"/> says it's paid into, null for the other types.
    /// </summary>
    [Description("The asset it pays into or takes money out of, for pay into asset only")]
    public Guid? AssetId { get; set; }
}
