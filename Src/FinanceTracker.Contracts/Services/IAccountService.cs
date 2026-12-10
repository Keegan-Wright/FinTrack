using FinanceTracker.Contracts.Account;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's bank accounts, for the accounts page and the dashboard snapshot.
/// </summary>
public interface IAccountService
{
    /// <summary>
    /// Every account the user has connected, each with its latest balance and most recent transactions.
    /// </summary>
    /// <param name="transactionsToReturn">How many of each account's newest transactions to include.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <remarks>
    /// Transaction dates are encrypted, so every transaction is loaded and sorted after decryption.
    /// </remarks>
    IAsyncEnumerable<AccountAndTransactions> GetAccountsAndMostRecentTransactionsAsync(
        int transactionsToReturn, CancellationToken cancellationToken);

    /// <summary>
    /// Sets whether one of the user's own accounts counts as a savings account. Choosing what the bank's type says
    /// goes back to following it.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="request">Whether it's a savings account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task ChangeSavingsAsync(Guid accountId, ChangeAccountSavings request, CancellationToken cancellationToken);

    /// <summary>
    /// Sets whether one of the user's own accounts is an ISA, for their tax year.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="request">Whether it's an ISA.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">It's a card.</exception>
    Task ChangeIsaAsync(Guid accountId, ChangeAccountIsa request, CancellationToken cancellationToken);
}
