namespace FinanceTracker.Domain.Rules;

/// <summary>
/// The note a rule gives a transaction, see <see cref="RuleActionType.AddNote"/>.
/// </summary>
/// <param name="Text">The note.</param>
/// <param name="RuleId">The rule that gave it.</param>
public sealed record RuleNote(string Text, Guid RuleId);
