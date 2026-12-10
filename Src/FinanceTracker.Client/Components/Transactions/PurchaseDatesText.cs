using System.Globalization;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// How the last day to return something bought, and its warranty's end, read on screen.
/// </summary>
public static class PurchaseDatesText
{
    /// <summary>
    /// Whether the dates can be set, on money out, or cleared on a transaction that has them.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool Offered(Transaction transaction) =>
        transaction.Amount < 0 || transaction.ReturnBy is not null || transaction.WarrantyUntil is not null;

    /// <summary>
    /// <c>Add return or warranty</c> when there's neither, <c>Edit return or warranty</c> when there is.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string ActionLabel(Transaction transaction)
    {
        if (transaction.ReturnBy is null && transaction.WarrantyUntil is null)
        {
            return "Add return or warranty";
        }

        return "Edit return or warranty";
    }

    /// <summary>
    /// e.g. <c>Return by 5 Nov 2026</c>.
    /// </summary>
    /// <param name="returnBy">The last day to return it.</param>
    public static string ReturnByChip(DateOnly returnBy) => $"Return by {Short(returnBy)}";

    /// <summary>
    /// e.g. <c>Warranty to 2 Dec 2028</c>.
    /// </summary>
    /// <param name="warrantyUntil">The last day of its warranty.</param>
    public static string WarrantyChip(DateOnly warrantyUntil) => $"Warranty to {Short(warrantyUntil)}";

    /// <summary>
    /// e.g. <c>The last day to return it is 5 November 2026</c>.
    /// </summary>
    /// <param name="returnBy">The last day to return it.</param>
    public static string ReturnByTitle(DateOnly returnBy) => $"The last day to return it is {Day(returnBy)}";

    /// <summary>
    /// e.g. <c>Under warranty until 2 December 2028</c>.
    /// </summary>
    /// <param name="warrantyUntil">The last day of its warranty.</param>
    public static string WarrantyTitle(DateOnly warrantyUntil) => $"Under warranty until {Day(warrantyUntil)}";

    /// <summary>
    /// e.g. <c>5 November 2026</c>, for the details.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// e.g. <c>5 Nov 2026</c>, for a chip.
    /// </summary>
    /// <param name="day">The day.</param>
    private static string Short(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
