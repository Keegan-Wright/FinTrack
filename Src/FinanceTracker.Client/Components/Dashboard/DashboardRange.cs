using FinanceTracker.Contracts.PayPeriods;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// The dates a dashboard load covers, worked out once from the user's pay before its parts load.
/// </summary>
/// <param name="Preset">The range chosen.</param>
/// <param name="FollowsPay">Whether this month is the pay period rather than the calendar month.</param>
/// <param name="From">The range's start, local time.</param>
/// <param name="To">The range's end, local time.</param>
/// <param name="PreviousPeriod">The pay period, or calendar month, before today's.</param>
/// <param name="Month">This month, whatever the range, the pay period's when months follow pay.</param>
public sealed record DashboardRange(
    DashboardRangePreset Preset,
    bool FollowsPay,
    DateTime From,
    DateTime To,
    PayPeriod PreviousPeriod,
    DateOnly Month)
{
    /// <summary>
    /// The dates the range is compared with. This month goes against the period before up to the same point in it, as
    /// bills fall at the same point after each payday. Any other range goes against as many days just before it.
    /// </summary>
    public (DateTime From, DateTime To) ComparedWith()
    {
        if (Preset != DashboardRangePreset.ThisMonth)
        {
            int days = (To.Date - From.Date).Days + 1;

            return (From.AddDays(-days), From);
        }

        DateTime start = PreviousPeriod.Start.ToDateTime(TimeOnly.MinValue);
        DateTime samePoint = start + (To - From);

        // The period before can be shorter than this one is so far
        if (samePoint > From)
        {
            return (start, From);
        }

        return (start, samePoint);
    }
}
