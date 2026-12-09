using FinanceTracker.Domain.Household;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <summary>
/// Household members' full names, as transactions and rules show them.
/// </summary>
internal static class HouseholdMemberNames
{
    /// <summary>
    /// The full names of <paramref name="owners"/>' household members, by id.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="owners">Whose household members.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, string>> LoadAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> owners, CancellationToken cancellationToken)
    {
        // Names are encrypted, so they're joined up once decrypted
        List<HouseholdMember> members = await context.HouseholdMembers.OwnedByAny(owners).AsNoTracking()
            .ToListAsync(cancellationToken);

        return members.ToDictionary(static x => x.Id, static x => $"{x.FirstName} {x.LastName}");
    }
}
