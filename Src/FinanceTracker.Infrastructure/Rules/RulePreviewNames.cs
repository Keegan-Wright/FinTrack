namespace FinanceTracker.Infrastructure.Rules;

/// <summary>
/// The user's tags, bills, debts and assets by id, so a preview names what would change.
/// </summary>
/// <param name="Tags">The tags, by id.</param>
/// <param name="Bills">The bills, by id.</param>
/// <param name="Debts">The debts, by id.</param>
/// <param name="HouseholdMembers">The household members, by id.</param>
/// <param name="Assets">The assets, by id.</param>
internal sealed record RulePreviewNames(
    IReadOnlyDictionary<Guid, string> Tags,
    IReadOnlyDictionary<Guid, string> Bills,
    IReadOnlyDictionary<Guid, string> Debts,
    IReadOnlyDictionary<Guid, string> HouseholdMembers,
    IReadOnlyDictionary<Guid, string> Assets);
