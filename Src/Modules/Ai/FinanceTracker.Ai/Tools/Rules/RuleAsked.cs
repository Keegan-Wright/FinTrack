namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// What a model asked a drafted rule to do, with names for what it points at.
/// </summary>
/// <param name="Conditions">What it looks for.</param>
/// <param name="AddTags">The names of the tags to add.</param>
/// <param name="Transfer">True to mark what matches as transfers, false as not, null to leave it.</param>
/// <param name="PayBill">The name of the bill it pays, null for none.</param>
/// <param name="PayDebt">The name of the debt it pays off, null for none.</param>
/// <param name="Note">The note to give, null for none.</param>
/// <param name="MatchAny">Whether any condition is enough, rather than all.</param>
/// <param name="Name">The rule's name, null to name it after its first condition.</param>
internal sealed record RuleAsked(List<DraftCondition> Conditions, List<string> AddTags, bool? Transfer,
    string? PayBill, string? PayDebt, string? Note, bool MatchAny, string? Name);
