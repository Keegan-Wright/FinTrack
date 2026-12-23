using FinanceTracker.Domain.PayPeriods;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// When and where budgets are worked out for the user.
/// </summary>
/// <param name="Calendar">The user's periods.</param>
/// <param name="TimeZone">Where the user is.</param>
/// <param name="Today">Today where the user is.</param>
internal sealed record BudgetWorkings(PayCalendar Calendar, TimeZoneInfo TimeZone, DateOnly Today);
