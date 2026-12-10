using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// How saying whether a transaction is savings interest reads on screen.
/// </summary>
public static class InterestText
{
    /// <summary>
    /// Whether the action shows. Only money in can be interest earned, so it's offered there, and on one already
    /// counted so it can be taken back.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool Offered(Transaction transaction) => transaction.Amount > 0 || transaction.IsInterest;

    /// <summary>
    /// <c>Counts as interest</c>, or <c>Not interest</c> for one already counted.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string ActionLabel(Transaction transaction)
    {
        if (transaction.IsInterest)
        {
            return "Not interest";
        }

        return "Counts as interest";
    }

    /// <summary>
    /// What's said once it's saved.
    /// </summary>
    /// <param name="isInterest">Whether it's interest now.</param>
    public static string Saved(bool isInterest)
    {
        if (isInterest)
        {
            return "Counted as interest on Tax year";
        }

        return "No longer counted as interest";
    }
}
