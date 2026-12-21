using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.Rules;

/// <summary>
/// The asset a rule says a transaction is for, see <see cref="RuleActionType.PayIntoAsset"/> and
/// <see cref="RuleActionType.AssetCost"/>.
/// </summary>
/// <param name="AssetId">The asset.</param>
/// <param name="RuleId">The rule that said so.</param>
/// <param name="Kind">Whether it changes the asset's value or is a cost of owning it.</param>
public sealed record RuleAsset(Guid AssetId, Guid RuleId, AssetLinkKind Kind = AssetLinkKind.Value);
