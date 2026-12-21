using System.ComponentModel;
using FinanceTracker.Contracts.Renewals;

namespace FinanceTracker.Contracts.Calendar;

/// <summary>
/// A renewal due, on the calendar.
/// </summary>
public class CalendarRenewalItem
{
    /// <summary>
    /// The renewal's id.
    /// </summary>
    [Description("The renewal's id")]
    public Guid RenewalId { get; init; }

    /// <summary>
    /// The renewal's name.
    /// </summary>
    [Description("Name of the renewal, e.g. Car insurance")]
    public required string Name { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    [Description("What it is, e.g. Insurance, Mot or Passport")]
    public RenewalKind Kind { get; init; }
}
