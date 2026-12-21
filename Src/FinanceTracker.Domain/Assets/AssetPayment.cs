using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Assets;

/// <summary>
/// Whether a transaction is money paid into an <see cref="Asset"/> or taken out of one, or a cost of owning it, who
/// decided and when. Kept on the <see cref="BankTransaction"/>, apart from its bill and debt payments.
/// </summary>
/// <param name="AssetId">The asset, null when the user says it's for none so no rule links it again.</param>
/// <param name="Source">Who decided, a rule or the user. A decision only replaces one from an equal or lower source.
/// </param>
/// <param name="DecidedAt">When it was decided.</param>
/// <param name="RuleId">The rule that decided, null unless <paramref name="Source"/> is
/// <see cref="DecisionSource.Rule"/>.</param>
/// <param name="Kind">Whether it changes the asset's value or is a cost of owning it.</param>
public sealed record AssetPayment(Guid? AssetId, DecisionSource Source, DateTime DecidedAt, Guid? RuleId = null,
    AssetLinkKind Kind = AssetLinkKind.Value)
{
    /// <summary>
    /// Whether it changes <paramref name="assetId"/>'s value, rather than being a cost of owning it.
    /// </summary>
    /// <param name="assetId">The asset.</param>
    public bool ChangesValueOf(Guid assetId) => AssetId == assetId && Kind == AssetLinkKind.Value;

    /// <summary>
    /// A rule decided it's for <paramref name="assetId"/>.
    /// </summary>
    /// <param name="assetId">The asset.</param>
    /// <param name="ruleId">The rule that decided.</param>
    /// <param name="decidedAt">When it was decided.</param>
    /// <param name="kind">Whether it changes the asset's value or is a cost of owning it.</param>
    public static AssetPayment FromRule(Guid assetId, Guid ruleId, DateTime decidedAt,
        AssetLinkKind kind = AssetLinkKind.Value) =>
        new(assetId, DecisionSource.Rule, decidedAt, ruleId, kind);

    /// <summary>
    /// Whether this says the same as <paramref name="other"/>, whenever each was decided.
    /// </summary>
    /// <param name="other">The decision to compare with.</param>
    public bool IsSameAs(AssetPayment? other) =>
        other is not null && this with { DecidedAt = other.DecidedAt } == other;
}
