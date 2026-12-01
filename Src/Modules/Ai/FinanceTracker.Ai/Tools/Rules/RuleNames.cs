namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// The names of what rules point at, by id. Anything not in them has been removed.
/// </summary>
/// <param name="Accounts">The accounts.</param>
/// <param name="Tags">The tags.</param>
/// <param name="Bills">The bills.</param>
/// <param name="Debts">The debts.</param>
internal sealed record RuleNames(IReadOnlyDictionary<Guid, string> Accounts, IReadOnlyDictionary<Guid, string> Tags,
    IReadOnlyDictionary<Guid, string> Bills, IReadOnlyDictionary<Guid, string> Debts);
