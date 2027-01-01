using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <summary>
/// Finds what each person in a household is paid, for the household's income and its payday allocation.
/// </summary>
internal static class HouseholdEarners
{
    /// <summary>
    /// The user and their household members, each with what's known of their income. The user's pay while their
    /// income follows it, each linked person's pay when the account it's paid into is in
    /// <paramref name="everything"/>, otherwise the monthly income on the Household page.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="everything">Every account the user can see.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The user first, then their members by name.</returns>
    public static async Task<List<HouseholdEarner>> ForAsync(FinanceTrackerContext context, Guid userId,
        AccountsInView everything, CancellationToken cancellationToken)
    {
        List<Domain.Household.HouseholdMember> members = await context.HouseholdMembers.OwnedBy(userId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Guid> payees =
        [
            userId,
            .. members.Where(static x => x.LinkedUserId is not null).Select(static x => x.LinkedUserId!.Value)
        ];

        List<PaySchedule> schedules = await context.PaySchedules.OwnedByAny(payees).AsNoTracking()
            .ToListAsync(cancellationToken);

        List<HouseholdEarner> earners =
            [You(members.SingleOrDefault(static x => x.IsSelf), PayOf(schedules, userId, everything))];

        foreach (Domain.Household.HouseholdMember member in members.Where(static x => !x.IsSelf)
                     .OrderBy(static x => x.FirstName).ThenBy(static x => x.LastName))
        {
            PaySchedule? pay = null;

            if (member.LinkedUserId is { } linkedUserId)
            {
                pay = PayOf(schedules, linkedUserId, everything);
            }

            earners.Add(new HouseholdEarner(member.Id, false,
                HouseholdMemberService.FullName(member.FirstName, member.LastName), pay, member.MonthlyIncome));
        }

        return earners;
    }

    /// <summary>
    /// The user, from their own member. Their income follows their pay unless they gave one themselves, and a user
    /// not yet in their own household has it follow their pay.
    /// </summary>
    /// <param name="self">Their own member, null before they're added to their household.</param>
    /// <param name="ownPay">Their pay, null until it's found.</param>
    private static HouseholdEarner You(Domain.Household.HouseholdMember? self, PaySchedule? ownPay)
    {
        if (self is null)
        {
            return new HouseholdEarner(null, true, null, ownPay, null);
        }

        PaySchedule? followed = self.IncomeFollowsPay ? ownPay : null;

        return new HouseholdEarner(self.Id, true, HouseholdMemberService.FullName(self.FirstName, self.LastName),
            followed, self.MonthlyIncome);
    }

    /// <summary>
    /// The pay of <paramref name="payee"/>, when it's paid into an account in <paramref name="everything"/>.
    /// </summary>
    private static PaySchedule? PayOf(List<PaySchedule> schedules, Guid payee, AccountsInView everything) =>
        schedules.SingleOrDefault(x => x.UserId == payee && everything.Contains(x.AccountId));
}
