using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// The last days what was bought can be returned and is under warranty.
/// </summary>
public class ChangePurchaseDates
{
    /// <summary>
    /// How many days before the last day to return something the user is reminded.
    /// </summary>
    public const int ReturnByReminderDays = 3;

    /// <summary>
    /// How many days before a warranty ends the user is reminded, about a month.
    /// </summary>
    public const int WarrantyReminderDays = 30;

    /// <summary>
    /// The last day to return it, null for none.
    /// </summary>
    [Description("The last day to return it, null for none")]
    public DateOnly? ReturnBy { get; set; }

    /// <summary>
    /// The last day of its warranty, null for none.
    /// </summary>
    [Description("The last day of its warranty, null for none")]
    public DateOnly? WarrantyUntil { get; set; }
}
