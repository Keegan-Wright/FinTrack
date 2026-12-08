using FinanceTracker.Domain.Classifications;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// A transaction, or a part of a split one, and the group it counts towards.
/// </summary>
/// <param name="Group">The group, null for none.</param>
/// <param name="Amount">Signed, negative is money out.</param>
internal sealed record GroupedAmount(TagGroup? Group, decimal Amount);
