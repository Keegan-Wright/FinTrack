using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Transactions;

/// <inheritdoc cref="ITransactionsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ITransactionsService>]
public class TransactionsService : ServiceBase<TransactionsService>, ITransactionsService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public TransactionsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<TransactionsService> logger, TimeProvider timeProvider, IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Transaction> GetAllTransactionsAsync(
        FilterTransactions filterTransactions,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        // A shared transaction's tags are its owner's, so theirs are named too. Only those on transactions in view
        // ever show
        Dictionary<Guid, string> customTags = await TagNames.LoadAsync(context, view, cancellationToken);

        List<TransactionFacts> matching =
            await MatchingAsync(context, view, filterTransactions, customTags, cancellationToken);

        List<BankTransaction> transactions =
            await LoadInOrderAsync(context, view, TransactionOrder.Newest(matching), cancellationToken);

        TransactionMapper mapper =
            await TransactionMapper.LoadAsync(context, view, customTags, transactions,
                _timeProvider.LocalTimeZone, cancellationToken);

        foreach (BankTransaction transaction in transactions)
        {
            yield return mapper.ToContract(transaction);
        }
    }

    /// <inheritdoc/>
    public async Task<TransactionPage> GetTransactionPageAsync(TransactionPageRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        Dictionary<Guid, string> customTags = await TagNames.LoadAsync(context, view, cancellationToken);

        List<TransactionFacts> matching =
            await MatchingAsync(context, view, request.Filter, customTags, cancellationToken);

        Dictionary<Guid, string> accountNames = await context.BankAccounts.InView(view)
            .ToDictionaryAsync(static x => x.Id, static x => x.DisplayName, cancellationToken);

        IEnumerable<ITransactionFacts> page = TransactionOrder.Sort(matching, request.Sorts, view, accountNames)
            .Skip(request.Page * request.PageSize)
            .Take(request.PageSize);

        List<BankTransaction> transactions = await LoadInOrderAsync(context, view, page, cancellationToken);

        TransactionMapper mapper =
            await TransactionMapper.LoadAsync(context, view, customTags, transactions,
                _timeProvider.LocalTimeZone, cancellationToken);

        return new TransactionPage
        {
            Transactions = transactions.Select(mapper.ToContract).ToList(), TotalCount = matching.Count
        };
    }

    /// <summary>
    /// The facts of every transaction in view matching <paramref name="filter"/>, see
    /// <see cref="MatchingTransactions"/>.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">What the user sees.</param>
    /// <param name="filter">The filters.</param>
    /// <param name="customTags">The tags' names, by id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<List<TransactionFacts>> MatchingAsync(FinanceTrackerContext context, AccountsInView view,
        FilterTransactions filter, Dictionary<Guid, string> customTags, CancellationToken cancellationToken) =>
        MatchingTransactions.ReadAsync(context, UserId, view, filter, customTags, _timeProvider.LocalTimeZone,
            cancellationToken);

    /// <summary>
    /// The whole transactions for <paramref name="ordered"/>, in the same order, their rows' integrity checked as
    /// they're read.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">What the user sees, checked again so only those in it are read.</param>
    /// <param name="ordered">Which transactions, in order.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<BankTransaction>> LoadInOrderAsync(FinanceTrackerContext context,
        AccountsInView view, IEnumerable<ITransactionFacts> ordered, CancellationToken cancellationToken)
    {
        List<Guid> ids = ordered.Select(static x => x.Id).ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, BankTransaction> byId = await context.BankTransactions.InView(view)
            .Where(x => ids.Contains(x.Id))
            .AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, cancellationToken);

        return ids.Select(byId.GetValueOrDefault).OfType<BankTransaction>().ToList();
    }

    /// <inheritdoc/>
    public Task<Transaction> HideBankClassificationAsync(Guid transactionId, ChangeBankClassification request,
        CancellationToken cancellationToken) =>
        ChangeAsync(transactionId, "hid a bank classification on", (_, transaction) =>
        {
            if (!transaction.ProviderClassifications.Contains(request.Classification, StringComparer.OrdinalIgnoreCase))
            {
                throw new DomainRuleException(
                    $"Transaction {transactionId} isn't classified as '{request.Classification}' by the bank.");
            }

            transaction.HideClassification(request.Classification);
            return Task.CompletedTask;
        }, cancellationToken);

    /// <inheritdoc/>
    public Task<Transaction> ShowBankClassificationAsync(Guid transactionId, ChangeBankClassification request,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "showed a bank classification on", (_, transaction) =>
        {
            transaction.ShowClassification(request.Classification);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> SplitAsync(Guid transactionId, SplitTransaction request,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "split", async (context, transaction) =>
        {
            // Their own tags, those shared with them, or one already on it, which on a shared transaction may be the
            // other person's
            List<Guid> onIt =
            [
                .. transaction.CustomClassificationIds, .. transaction.Splits.Select(static x => x.TagId)
                    .OfType<Guid>()
            ];

            List<Guid> tagIds = request.Parts.Select(static x => x.TagId).OfType<Guid>().Distinct().ToList();

            Guid userId = UserId;

            List<Guid> sharedWithThem = await context.ChosenSharesWith(userId, ShareItemType.Classification)
                .Select(static x => x.ItemId)
                .ToListAsync(cancellationToken);

            List<CustomClassification> tags = await context.CustomClassifications
                .Where(x => tagIds.Contains(x.Id) &&
                            (x.UserId == userId || onIt.Contains(x.Id) || sharedWithThem.Contains(x.Id)))
                .ToListAsync(cancellationToken);

            List<TransactionSplit> parts = request.Parts
                .Select(static x => new TransactionSplit(x.Amount, x.TagId, Trimmed(x.Note), x.HouseholdMemberId))
                .ToList();

            await CheckMembersAsync(context, transaction, parts, cancellationToken);

            try
            {
                transaction.Split(parts, tags, UserId, sharedWithThem);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                throw new CannotSplitTransactionException(exception.Message, exception);
            }

            foreach (CustomClassification tag in tags.Where(x => x.UserId == userId))
            {
                await AnnotationShares.ShareWithOwnerAsync(context, userId, transaction,
                    ShareItemType.Classification, tag.Id, _timeProvider.UtcNow, cancellationToken);
            }
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> UnsplitAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "unsplit", (_, transaction) =>
        {
            transaction.Unsplit();
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> ChangeBelongingAsync(Guid transactionId, ChangeTransactionBelonging request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ChangeAsync(transactionId, "said who owns", async (context, transaction) =>
        {
            if (transaction.UserId != UserId)
            {
                throw new DomainRuleException("Only the account's owner can say who a transaction belongs to.");
            }

            await HouseholdBelonging.BelongToAsync(context, transaction, UserId, request.BelongsToHouseholdMemberId,
                cancellationToken);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> ChangeNoteAsync(Guid transactionId, ChangeTransactionNote request,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "wrote a note on", (_, transaction) =>
        {
            transaction.ChangeNote(request.Note);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> ChangeInterestAsync(Guid transactionId, ChangeTransactionInterest request,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "changed interest on", (_, transaction) =>
        {
            transaction.ChooseInterest(request.IsInterest);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Transaction> ChangePurchaseDatesAsync(Guid transactionId, ChangePurchaseDates request,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(transactionId, "changed return and warranty dates on", (_, transaction) =>
        {
            transaction.ChangePurchaseDates(request.ReturnBy, request.WarrantyUntil, _timeProvider.LocalTimeZone);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Transaction> GetTransactionAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.InView(view).AsNoTracking()
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);

        TransactionMapper mapper = await TransactionMapper.LoadAsync(context, view, [transaction],
            _timeProvider.LocalTimeZone, cancellationToken);

        return mapper.ToContract(transaction);
    }

    /// <summary>
    /// Checks the parts given to household members are for the user's own members, and not on a joint account,
    /// whose spending is already shared.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="transaction">The transaction being split.</param>
    /// <param name="parts">The parts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="CannotSplitTransactionException">A member isn't the user's, or it's a joint account.
    /// </exception>
    private async Task CheckMembersAsync(FinanceTrackerContext context, BankTransaction transaction,
        List<TransactionSplit> parts, CancellationToken cancellationToken)
    {
        List<Guid> memberIds = parts.Select(static x => x.HouseholdMemberId).OfType<Guid>().Distinct().ToList();

        if (memberIds.Count == 0)
        {
            return;
        }

        Guid userId = UserId;

        // A part for the user themselves is their own part, with no member
        int theirs = await context.HouseholdMembers.OwnedBy(userId)
            .CountAsync(x => !x.IsSelf && memberIds.Contains(x.Id), cancellationToken);

        if (theirs != memberIds.Count)
        {
            throw new CannotSplitTransactionException("That person isn't in your household.");
        }

        Guid accountId = transaction.AccountId;

        bool joint = await context.JointAccounts
            .AnyAsync(x => x.ShownAccountId == accountId || x.HiddenAccountId == accountId, cancellationToken);

        if (joint)
        {
            throw new CannotSplitTransactionException(
                "Spending on a joint account is already shared, so it can't be split with someone.");
        }
    }

    /// <summary>
    /// A note trimmed, null when it's blank.
    /// </summary>
    /// <param name="note">The note.</param>
    private static string? Trimmed(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        return note.Trim();
    }

    /// <summary>
    /// Makes <paramref name="change"/> to a transaction the user can change, their own or one on an account shared
    /// with changes allowed, and returns it as it is now.
    /// </summary>
    /// <param name="transactionId">The transaction.</param>
    /// <param name="action">What the change was, for the log, e.g. <c>split</c>.</param>
    /// <param name="change">The change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The user can't change any such transaction.</exception>
    private async Task<Transaction> ChangeAsync(Guid transactionId, string action,
        Func<FinanceTrackerContext, BankTransaction, Task> change, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.ChangeableIn(changeable)
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);

        await change(context, transaction);
        context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, action, "transaction", transactionId);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        TransactionMapper mapper = await TransactionMapper.LoadAsync(context, view, [transaction],
            _timeProvider.LocalTimeZone, cancellationToken);

        return mapper.ToContract(transaction);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<TransactionAccountFilter> GetAccountsForTransactionFiltersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Names are encrypted, so they're ordered once decrypted
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<TransactionAccountFilter> accounts = await context.BankAccounts.InView(view)
            .AsNoTracking()
            .Select(static x => new TransactionAccountFilter
            {
                AccountId = x.Id, AccountName = x.DisplayName, Currency = x.Currency
            })
            .ToListAsync(cancellationToken);

        foreach (TransactionAccountFilter account in accounts.OrderBy(static x => x.AccountName,
                     StringComparer.CurrentCultureIgnoreCase))
        {
            yield return account;
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<TransactionProviderFilter> GetProvidersForTransactionFiltersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own banks, and the banks behind accounts shared with them, a shared account's being its owner's
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        List<Guid> sharedIds = view.SharedAccountIds.ToList();

        List<Guid> sharedConnectionIds = await context.BankAccounts
            .Where(x => sharedIds.Contains(x.Id))
            .Select(static x => x.ConnectionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        Guid userId = UserId;

        // Names are encrypted, so they're ordered once decrypted
        List<TransactionProviderFilter> providers = await context.BankConnections
            .Where(x => x.UserId == userId || sharedConnectionIds.Contains(x.Id))
            .AsNoTracking()
            .Select(static x => new TransactionProviderFilter { ProviderId = x.Id, ProviderName = x.Name })
            .ToListAsync(cancellationToken);

        foreach (TransactionProviderFilter provider in providers.OrderBy(static x => x.ProviderName,
                     StringComparer.CurrentCultureIgnoreCase))
        {
            yield return provider;
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<TransactionTypeFilter> GetTypesForTransactionFiltersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Encrypted, so equal types only compare equal, and are ordered, once decrypted
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<TransactionType> types = await context.BankTransactions.InView(view)
            .Select(static x => x.Type)
            .ToListAsync(cancellationToken);

        foreach (string type in types.Distinct()

                     .Select(static x => x.ToString())
                     .Order(StringComparer.CurrentCultureIgnoreCase))
        {
            yield return new TransactionTypeFilter { TransactionType = type };
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<TransactionCategoryFilter> GetCategoriesForTransactionFiltersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Encrypted, so equal categories only compare equal, and are ordered, once decrypted
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<string> categories = await context.BankTransactions.InView(view)
            .Select(static x => x.Category)
            .ToListAsync(cancellationToken);

        foreach (string category in categories.Distinct().Order(StringComparer.CurrentCultureIgnoreCase))
        {
            yield return new TransactionCategoryFilter { TransactionCategory = category };
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<TransactionTagFilter> GetTagsForTransactionFiltersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Unable to use .SelectMany on the encrypted column ProviderClassifications. Hidden ones are left out unless
        // another transaction still shows them
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        var materialisedClassifications = await context.BankTransactions
            .InView(view)
            .AsNoTracking()
            .Select(static x => new { x.ProviderClassifications, x.HiddenClassifications, x.CustomClassificationIds })
            .ToListAsync(cancellationToken);

        List<string> providerTags = materialisedClassifications
            .SelectMany(static x => HiddenClassification.Visible(x.ProviderClassifications, x.HiddenClassifications))
            .Distinct()
            .ToList();

        // Their own tags, and anyone else's on a transaction in view, such as the other person's on a shared one
        HashSet<Guid> onTransactions = materialisedClassifications
            .SelectMany(static x => x.CustomClassificationIds)
            .ToHashSet();

        Dictionary<Guid, string> tagNames = await TagNames.LoadAsync(context, view, cancellationToken);
        Guid userId = UserId;

        List<Guid> ownTagIds = await context.CustomClassifications.OwnedBy(userId)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken);

        List<string> customTags = tagNames
            .Where(x => onTransactions.Contains(x.Key) || ownTagIds.Contains(x.Key))
            .Select(static x => x.Value)
            .Distinct()
            .ToList();

        foreach (string tag in providerTags.Union(customTags).Order(StringComparer.CurrentCultureIgnoreCase))
        {
            yield return new TransactionTagFilter { Tag = tag };
        }
    }
}
