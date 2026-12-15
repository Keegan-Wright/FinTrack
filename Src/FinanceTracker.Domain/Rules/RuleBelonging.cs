namespace FinanceTracker.Domain.Rules;

/// <summary>
/// The household member a rule says a transaction belongs to, see <see cref="RuleActionType.BelongTo"/>.
/// </summary>
/// <param name="HouseholdMemberId">The member.</param>
/// <param name="RuleId">The rule that said so.</param>
public sealed record RuleBelonging(Guid HouseholdMemberId, Guid RuleId);
