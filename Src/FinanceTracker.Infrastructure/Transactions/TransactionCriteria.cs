using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// Transaction filters shared by the transaction listing and reports.
/// </summary>
/// <param name="AccountIds">The accounts chosen.</param>
/// <param name="ProviderIds">The banks chosen.</param>
/// <param name="Types">Money in, money out or both.</param>
/// <param name="Categories">The bank's categories chosen.</param>
/// <param name="Tags">The tags, by id.</param>
/// <param name="SearchTerm">The text searched for, null for none.</param>
/// <param name="FromDate">The first day, null from the start.</param>
/// <param name="ToDate">The last day, null up to today.</param>
/// <param name="BillIds">The bills chosen.</param>
/// <param name="DebtIds">The debts chosen.</param>
/// <param name="SavingsGoalIds">The savings goals chosen.</param>
/// <param name="Currencies">The currencies chosen, by ISO code.</param>
internal sealed record TransactionCriteria(
    IReadOnlyCollection<Guid>? AccountIds,
    IReadOnlyCollection<Guid>? ProviderIds,
    IReadOnlyCollection<string>? Types,
    IReadOnlyCollection<string>? Categories,
    IReadOnlyCollection<string>? Tags,
    string? SearchTerm,
    DateTime? FromDate,
    DateTime? ToDate,
    IReadOnlyCollection<Guid>? BillIds,
    IReadOnlyCollection<Guid>? DebtIds,
    IReadOnlyCollection<Guid>? SavingsGoalIds,
    IReadOnlyCollection<string>? Currencies)
{
    /// <summary>
    /// The goals chosen in <see cref="SavingsGoalIds"/>, see <see cref="WithSavingsGoalsAsync"/>.
    /// </summary>
    private IReadOnlyList<SavingsGoal> _savingsGoals = [];

    private TimeZoneInfo _timeZone = TimeZoneInfo.Utc;

    /// <summary>
    /// The text read from each transaction's documents, by transaction, see <see cref="WithDocumentTextsAsync"/>.
    /// </summary>
    private ILookup<Guid, string>? _documentTexts;

    public static TransactionCriteria From(FilterTransactions filter) => new(filter.AccountIds, filter.ProviderIds,
        filter.Types, filter.Categories, filter.Tags, filter.SearchTerm, filter.FromDate, filter.ToDate,
        filter.BillIds, filter.DebtIds, filter.SavingsGoalIds, filter.Currencies);

    /// <summary>
    /// Loads the goals chosen in <see cref="SavingsGoalIds"/>, which <see cref="MatchesClientFilters"/> needs to tell
    /// what counts towards them. Goals that aren't the user's are left out, so they match nothing.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="timeZone">Where the user is, for the day a tag goal tracks from.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransactionCriteria> WithSavingsGoalsAsync(FinanceTrackerContext context, Guid userId,
        TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        if (SavingsGoalIds is not { Count: > 0 })
        {
            return this;
        }

        List<SavingsGoal> goals = await context.SavingsGoals.OwnedBy(userId).AsNoTracking()
            .Where(x => SavingsGoalIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        return this with { _savingsGoals = goals, _timeZone = timeZone };
    }

    /// <summary>
    /// Loads the text read from the documents on transactions the user sees, e.g. a receipt's items, which a search
    /// looks in too. Only loaded when there's something to search for.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">What the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransactionCriteria> WithDocumentTextsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        if (SearchTerm is null)
        {
            return this;
        }

        IQueryable<BankTransaction> transactions = context.BankTransactions.InView(view);

        List<KeyValuePair<Guid, string>> texts = await context.Documents.AsNoTracking()
            .Where(x => x.Text != null && transactions.Any(t => t.Id == x.TransactionId))
            .Select(static x => new KeyValuePair<Guid, string>(x.TransactionId!.Value, x.Text!))
            .ToListAsync(cancellationToken);

        return this with { _documentTexts = texts.ToLookup(static x => x.Key, static x => x.Value) };
    }

    /// <param name="query">The query.</param>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">What the user sees, so choosing a joint account takes in the hidden copy's transactions
    /// that fill in for it.</param>
    public IQueryable<BankTransaction> ApplyServerFilters(IQueryable<BankTransaction> query,
        FinanceTrackerContext context, AccountsInView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        if (view.WithFillingCopies(AccountIds) is { Count: > 0 } accountIds)
        {
            query = query.Where(x => accountIds.Contains(x.AccountId));
        }

        if (BillIds is { Count: > 0 })
        {
            query = query.Where(x => x.BillPayment != null && x.BillPayment.BillId != null &&
                                     BillIds.Contains(x.BillPayment.BillId.Value));
        }

        if (DebtIds is { Count: > 0 })
        {
            query = query.Where(x => x.DebtPayment != null && x.DebtPayment.DebtId != null &&
                                     DebtIds.Contains(x.DebtPayment.DebtId.Value));
        }

        // A hidden copy filling a gap is at its shown copy's bank, as far as the user's concerned
        if (ProviderIds is { Count: > 0 })
        {
            IReadOnlyList<Guid> filling = view.FillingAccountIds;

            query = query.Where(x =>
                context.BankAccounts.Any(a => a.Id == x.AccountId && ProviderIds.Contains(a.ConnectionId)) ||
                (filling.Contains(x.AccountId) && context.JointAccounts.Any(j =>
                    j.HiddenAccountId == x.AccountId &&
                    context.BankAccounts.Any(a => a.Id == j.ShownAccountId && ProviderIds.Contains(a.ConnectionId)))));
        }

        // exact range is filtered once decrypted
        return query.WhereEncryptedDayWithin(x => x.OccurredAt, FromDate, ToDate, context);
    }

    /// <summary>
    /// Whether the description, the note or the text read from one of the transaction's documents contains
    /// <paramref name="term"/>, in any case.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="description">What the user is shown of the description.</param>
    /// <param name="term">What's searched for.</param>
    private bool Mentions(ITransactionFacts transaction, string description, string term)
    {
        if (description.Contains(term, StringComparison.CurrentCultureIgnoreCase))
        {
            return true;
        }

        if (transaction.Note?.Contains(term, StringComparison.CurrentCultureIgnoreCase) == true)
        {
            return true;
        }

        if (_documentTexts is null)
        {
            return false;
        }

        return _documentTexts[transaction.Id].Any(x => x.Contains(term, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>
    /// Filters on encrypted columns, which can only be compared once decrypted.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    /// <param name="view">What the user sees, so a search only finds a description they'd be shown, see
    /// <see cref="PrivateTransfers"/>.</param>
    public bool MatchesClientFilters(ITransactionFacts transaction, IReadOnlyDictionary<Guid, string> customTags,
        AccountsInView view)
    {
        if (Types is { Count: > 0 } &&
            !Types.Any(x => Enum.TryParse(x, true, out TransactionType type) && type == transaction.Type))
        {
            return false;
        }

        if (Categories is { Count: > 0 } && !Categories.Contains(transaction.Category))
        {
            return false;
        }

        if (Currencies is { Count: > 0 } &&
            !Currencies.Contains(transaction.Currency, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (SearchTerm is not null && !Mentions(transaction, view.DescriptionOf(transaction), SearchTerm))
        {
            return false;
        }

        if (FromDate is { } fromDate && transaction.OccurredAt < fromDate)
        {
            return false;
        }

        if (ToDate is { } toDate && transaction.OccurredAt > toDate)
        {
            return false;
        }

        if (SavingsGoalIds is { Count: > 0 } && !_savingsGoals.Any(x => x.Counts(transaction, _timeZone)))
        {
            return false;
        }

        return Tags is not { Count: > 0 } || GetTags(transaction, customTags).Any(Tags.Contains);
    }

    /// <summary>
    /// Provider tags the user hasn't hidden followed by the names of applied custom classifications.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    public static IEnumerable<string>
        GetTags(ITransactionFacts transaction, IReadOnlyDictionary<Guid, string> customTags) =>
        transaction.VisibleProviderClassifications.Concat(transaction.CustomClassificationIds
            .Select(id => customTags.GetValueOrDefault(id))
            .OfType<string>());
}
