using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Rules;

/// <summary>
/// What a user's rules would do to one transaction, from <see cref="RuleEvaluator.Evaluate"/>. Nothing has changed
/// here so it can be shown as a preview.
/// </summary>
/// <param name="Tags">The tags to add, each with the rule that added it.</param>
/// <param name="Transfer">The transfer answer, null when no rule gave one.</param>
/// <param name="HiddenClassifications">The bank's classifications to hide, each with the rule that hid it.</param>
/// <param name="Bill">The bill it pays, null when no rule said.</param>
/// <param name="Debt">The debt it pays off, null when no rule said.</param>
public sealed record RuleOutcome(
    IReadOnlyList<RuleTag> Tags,
    RuleTransfer? Transfer,
    IReadOnlyList<HiddenClassification> HiddenClassifications,
    RuleBill? Bill = null,
    RuleDebt? Debt = null)
{
    /// <summary>
    /// The asset it's paid into, null when no rule said.
    /// </summary>
    public RuleAsset? Asset { get; init; }

    /// <summary>
    /// How to split it, null when no rule said.
    /// </summary>
    public RuleSplit? Split { get; init; }

    /// <summary>
    /// The note to give it, null when no rule gave one.
    /// </summary>
    public RuleNote? Note { get; init; }

    /// <summary>
    /// The household member it belongs to, null when no rule said.
    /// </summary>
    public RuleBelonging? Belonging { get; init; }

    /// <summary>
    /// The rules that matched, in the order they ran, whether or not their actions changed anything.
    /// </summary>
    public IReadOnlyList<Guid> MatchedRuleIds { get; init; } = [];

    /// <summary>
    /// Tags and a transfer answer, hiding nothing.
    /// </summary>
    /// <param name="tags">The tags to add, each with the rule that added it.</param>
    /// <param name="transfer">The transfer answer, null when no rule gave one.</param>
    public RuleOutcome(IReadOnlyList<RuleTag> tags, RuleTransfer? transfer) : this(tags, transfer, [])
    {
    }

    /// <summary>
    /// Nothing to do.
    /// </summary>
    public static RuleOutcome None { get; } = new([], null);
}
