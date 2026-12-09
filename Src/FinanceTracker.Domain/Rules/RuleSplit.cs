namespace FinanceTracker.Domain.Rules;

/// <summary>
/// How a rule says to split a transaction, see <see cref="RuleActionType.SplitPart"/>.
/// </summary>
/// <param name="Parts">The parts, adding up to 100%.</param>
/// <param name="RuleId">The rule that said so.</param>
public sealed record RuleSplit(IReadOnlyList<RuleSplitShare> Parts, Guid RuleId);
