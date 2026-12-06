using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using ContractSplit = FinanceTracker.Contracts.Classifications.TagGroupSplit;
using DomainSplit = FinanceTracker.Domain.Classifications.TagGroupSplit;

namespace FinanceTracker.Infrastructure.Classification;

/// <summary>
/// Reads a user's split of money in between needs, wants and savings.
/// </summary>
internal static class TagGroupSplits
{
    /// <summary>
    /// <paramref name="userId"/>'s split, 50/30/20 when they haven't changed it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<ContractSplit> ReadAsync(FinanceTrackerContext context, Guid userId,
        CancellationToken cancellationToken)
    {
        DomainSplit? split = await context.TagGroupSplits.OwnedBy(userId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return ToContract(split ?? new DomainSplit(userId));
    }

    /// <summary>
    /// The split as the API gives it.
    /// </summary>
    /// <param name="split">The split.</param>
    public static ContractSplit ToContract(DomainSplit split) =>
        new() { Needs = split.Needs, Wants = split.Wants, Savings = split.Savings };
}
