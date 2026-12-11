namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// The dates a dashboard load covers, worked out once from the user's pay before its parts load.
/// </summary>
/// <param name="Preset">The range chosen.</param>
/// <param name="FollowsPay">Whether this month is the pay period rather than the calendar month.</param>
/// <param name="From">The range's start, local time.</param>
/// <param name="To">The range's end, local time.</param>
/// <param name="Month">This month, whatever the range, the pay period's when months follow pay.</param>
public sealed record DashboardRange(
    DashboardRangePreset Preset,
    bool FollowsPay,
    DateTime From,
    DateTime To,
    DateOnly Month);
