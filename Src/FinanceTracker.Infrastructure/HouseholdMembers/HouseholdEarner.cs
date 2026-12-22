using FinanceTracker.Contracts.Household;
using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <summary>
/// One person in the household and what's known of their income, see
/// <see cref="HouseholdMemberService.GetHouseholdIncomeAsync"/>.
/// </summary>
/// <param name="HouseholdMemberId">The household member, null for a user not yet in their own household.</param>
/// <param name="IsYou">Whether it's the user themselves.</param>
/// <param name="Name">Their full name, null for a user not yet in their own household.</param>
/// <param name="Pay">The pay their income follows, the user's own while it follows pay, or a linked person's whose
/// pay account the user can see.</param>
/// <param name="Entered">Their monthly income on the Household page.</param>
internal sealed record HouseholdEarner(
    Guid? HouseholdMemberId,
    bool IsYou,
    string? Name,
    PaySchedule? Pay,
    decimal? Entered)
{
    /// <summary>
    /// Where their income comes from, the pay it follows over what was entered.
    /// </summary>
    public IncomeSource Source
    {
        get
        {
            if (Pay is not null)
            {
                return IncomeSource.Pay;
            }

            if (Entered > 0)
            {
                return IncomeSource.Entered;
            }

            return IncomeSource.None;
        }
    }

    /// <summary>
    /// What they take home a month, their latest pay or what was entered.
    /// </summary>
    public decimal Monthly
    {
        get
        {
            if (Pay is not null)
            {
                return Pay.Amount;
            }

            return Math.Max(0m, Entered ?? 0m);
        }
    }
}
