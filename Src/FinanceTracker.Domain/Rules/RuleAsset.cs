namespace FinanceTracker.Domain.Rules;

/// <summary>
/// The asset a rule says a transaction is paid into, see <see cref="RuleActionType.PayIntoAsset"/>.
/// </summary>
/// <param name="AssetId">The asset.</param>
/// <param name="RuleId">The rule that said so.</param>
public sealed record RuleAsset(Guid AssetId, Guid RuleId);
