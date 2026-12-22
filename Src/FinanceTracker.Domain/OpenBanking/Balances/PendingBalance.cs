using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.OpenBanking.Balances;

/// <summary>
/// An account's balance once the money still pending out of it has gone, so it matches what the bank's app shows.
/// </summary>
/// <remarks>
/// The bank's current balance leaves pending transactions out, and its available balance takes them off but adds any
/// overdraft. Pending money in isn't counted until it settles, so the balance never looks bigger than it will be.
/// </remarks>
public static class PendingBalance
{
    /// <summary>
    /// The money still pending out, as a positive amount. Settled transactions and pending money in aren't counted.
    /// </summary>
    /// <param name="transactions">An account's transactions.</param>
    public static decimal PendingOut(IEnumerable<BankTransaction> transactions)
    {
        ArgumentNullException.ThrowIfNull(transactions);

        return -transactions.Where(static x => x.IsPending && x.Amount < 0).Sum(static x => x.Amount);
    }

    /// <summary>
    /// The balance less what's pending out. For a card that's what's owed, more negative by what's pending.
    /// </summary>
    /// <param name="balance">The balance the bank gave.</param>
    /// <param name="pendingOut">The money still pending out, as a positive amount.</param>
    public static decimal AfterPending(AccountBalance balance, decimal pendingOut)
    {
        ArgumentNullException.ThrowIfNull(balance);

        return balance.Current - pendingOut;
    }

    /// <summary>
    /// What a low balance alert watches. For an account the balance after pending, for a card the credit left.
    /// </summary>
    /// <param name="kind">Whether it's an account or a card.</param>
    /// <param name="balance">The balance the bank gave.</param>
    /// <param name="pendingOut">The money still pending out, as a positive amount.</param>
    public static decimal Watched(BankAccountKind kind, AccountBalance balance, decimal pendingOut)
    {
        ArgumentNullException.ThrowIfNull(balance);

        if (kind == BankAccountKind.Card)
        {
            return balance.Available;
        }

        return AfterPending(balance, pendingOut);
    }
}
