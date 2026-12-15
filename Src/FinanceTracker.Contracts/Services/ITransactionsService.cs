using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The signed in user's transactions and the values they can be filtered by.
/// </summary>
/// <remarks>
/// Most transaction columns are encrypted, so filtering beyond account and provider happens after decryption.
/// </remarks>
public interface ITransactionsService
{
    /// <summary>
    /// The user's transactions matching <paramref name="filterTransactions"/>, newest first.
    /// </summary>
    /// <param name="filterTransactions">The filters, empty ones match everything.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<Transaction> GetAllTransactionsAsync(FilterTransactions filterTransactions,
        CancellationToken cancellationToken);

    /// <summary>
    /// One page of the user's transactions matching the request's filter, sorted as it asks, with how many match in
    /// all. Validate the request with <see cref="Validation.TransactionPageRequestValidator"/> first.
    /// </summary>
    /// <param name="request">The filter, page and sorting.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<TransactionPage> GetTransactionPageAsync(TransactionPageRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Hides one of the bank's classifications on one of the user's transactions, leaving it out of its tags, the
    /// filters and reports. No rule shows it again. Validate the request with
    /// <see cref="Validation.ChangeBankClassificationValidator"/> first.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user has no transaction with <paramref name="transactionId"/>,
    /// or the bank didn't classify it that way.</exception>
    Task<Transaction> HideBankClassificationAsync(Guid transactionId, ChangeBankClassification request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Shows again a bank classification the user hid on one of their transactions. One a rule hid stays hidden until
    /// the rule changes. Validate the request with <see cref="Validation.ChangeBankClassificationValidator"/> first.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user has no transaction with
    /// <paramref name="transactionId"/>.</exception>
    Task<Transaction> ShowBankClassificationAsync(Guid transactionId, ChangeBankClassification request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Splits one of the user's transactions into tagged parts, replacing any split before. Its tags become the parts
    /// tags and rules leave them alone from now on. Validate the request with
    /// <see cref="Validation.SplitTransactionValidator"/> first.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user has no transaction with
    /// <paramref name="transactionId"/>.</exception>
    /// <exception cref="CannotSplitTransactionException">It's pending, or the parts don't add up to its amount, are
    /// signed the other way or use a tag the user doesn't have.</exception>
    Task<Transaction> SplitAsync(Guid transactionId, SplitTransaction request, CancellationToken cancellationToken);

    /// <summary>
    /// Puts one of the user's split transactions back together, keeping its parts' tags on the whole amount. Nothing
    /// happens to one that isn't split.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user has no transaction with
    /// <paramref name="transactionId"/>.</exception>
    Task<Transaction> UnsplitAsync(Guid transactionId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the user's note on one of their transactions, or clears it with a blank one. Rules leave the note alone
    /// from then on. Validate the request with <see cref="Validation.ChangeTransactionNoteValidator"/> first.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user can't change a transaction with
    /// <paramref name="transactionId"/>.</exception>
    Task<Transaction> ChangeNoteAsync(Guid transactionId, ChangeTransactionNote request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Says who in the household one of the user's transactions belongs to, or that it's the household's as a whole.
    /// Just me leaves out one that belongs to someone else. Only the account's owner can say.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user can't change a transaction with
    /// <paramref name="transactionId"/>, or it's on someone else's account.</exception>
    Task<Transaction> ChangeBelongingAsync(Guid transactionId, ChangeTransactionBelonging request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Says whether one of the user's transactions is savings interest earned, for their tax year. Saying what the
    /// bank's category says goes back to following it.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user can't change a transaction with
    /// <paramref name="transactionId"/>, or it's money out said to be interest.</exception>
    Task<Transaction> ChangeInterestAsync(Guid transactionId, ChangeTransactionInterest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Sets the last days what one of the user's purchases can be returned and is under warranty, each with a
    /// reminder before it. Nulls clear them.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="InvalidOperationException">The user can't change a transaction with
    /// <paramref name="transactionId"/>, it's money in, or a date is before the day it was bought.</exception>
    Task<Transaction> ChangePurchaseDatesAsync(Guid transactionId, ChangePurchaseDates request,
        CancellationToken cancellationToken);

    /// <summary>
    /// One transaction the user sees, their own or one on an account shared with them, e.g. to show it again after
    /// a document is added.
    /// </summary>
    /// <exception cref="NotFoundException">The user sees no transaction with <paramref name="transactionId"/>.
    /// </exception>
    Task<Transaction> GetTransactionAsync(Guid transactionId, CancellationToken cancellationToken);

    /// <summary>
    /// The user's accounts, for the account filter.
    /// </summary>
    IAsyncEnumerable<TransactionAccountFilter> GetAccountsForTransactionFiltersAsync(
        CancellationToken cancellationToken);

    /// <summary>
    /// The user's bank connections, for the provider filter.
    /// </summary>
    IAsyncEnumerable<TransactionProviderFilter> GetProvidersForTransactionFiltersAsync(
        CancellationToken cancellationToken);

    /// <summary>
    /// Each transaction type found in the user's transactions, once.
    /// </summary>
    IAsyncEnumerable<TransactionTypeFilter> GetTypesForTransactionFiltersAsync(
        CancellationToken cancellationToken);

    /// <summary>
    /// Each provider category found in the user's transactions, once.
    /// </summary>
    IAsyncEnumerable<TransactionCategoryFilter> GetCategoriesForTransactionFiltersAsync(
        CancellationToken cancellationToken);

    /// <summary>
    /// Each tag the user can filter by, once: provider classifications found on their transactions and all their
    /// custom classifications.
    /// </summary>
    IAsyncEnumerable<TransactionTagFilter> GetTagsForTransactionFiltersAsync(
        CancellationToken cancellationToken);
}
