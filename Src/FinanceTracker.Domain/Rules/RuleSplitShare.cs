namespace FinanceTracker.Domain.Rules;

/// <summary>
/// One part of a <see cref="RuleSplit"/>.
/// </summary>
/// <param name="Percent">How much of the transaction it is.</param>
/// <param name="TagId">The tag it counts under, null to leave it untagged.</param>
/// <param name="HouseholdMemberId">The household member it's for, null when it's the owner's own.</param>
public sealed record RuleSplitShare(decimal Percent, Guid? TagId, Guid? HouseholdMemberId);
