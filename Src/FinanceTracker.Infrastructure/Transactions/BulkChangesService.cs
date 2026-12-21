using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Classification;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.MoneyOwed;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;
using DomainAssetLinkKind = FinanceTracker.Domain.Assets.AssetLinkKind;
using DomainBill = FinanceTracker.Domain.Bills.Bill;
using DomainDebt = FinanceTracker.Domain.Debts.Debt;

namespace FinanceTracker.Infrastructure.Transactions;

/// <inheritdoc cref="IBulkChangesService"/>
/// <remarks>
/// Each change goes through the same helpers as changing one transaction, with the same checks and the same record
/// for owners of shared accounts. Everything's saved at once, so either all of it is changed or none of it.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBulkChangesService>]
public class BulkChangesService : ServiceBase<BulkChangesService>, IBulkChangesService
{
    private const string Entity = "transactions";

    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly ITransferMatchingService _transferMatchingService;
    private readonly IServiceScopeFactory _serviceScopeFactory;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    /// <param name="transferMatchingService">Matches transfers again around what's marked.</param>
    /// <param name="serviceScopeFactory">Makes the scopes matching runs in for another owner.</param>
    public BulkChangesService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BulkChangesService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, ITransferMatchingService transferMatchingService,
        IServiceScopeFactory serviceScopeFactory)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _transferMatchingService = transferMatchingService;
        _serviceScopeFactory = serviceScopeFactory;
    }

    /// <inheritdoc/>
    public async Task<ChangedTransactions> ChangeAsync(ChangeTransactions request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<Guid> ids = await TargetIdsAsync(context, request, cancellationToken);

        if (ids.Count > ChangeTransactions.MaxTransactions)
        {
            throw new DomainRuleException(
                $"That's {ids.Count:n0} transactions. Change at most {ChangeTransactions.MaxTransactions:n0} at " +
                "once, so narrow the filters first.");
        }

        int changed = await ApplyAsync(context, request, ids, cancellationToken);

        return new ChangedTransactions { Changed = changed, Skipped = ids.Count - changed };
    }

    /// <summary>
    /// Makes the change, saves it, and does what follows it, e.g. matching transfers again.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="request">The change.</param>
    /// <param name="ids">The transactions it's for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    private Task<int> ApplyAsync(FinanceTrackerContext context, ChangeTransactions request, List<Guid> ids,
        CancellationToken cancellationToken) => request.Change switch
    {
        BulkChange.AddTags => AddTagsAsync(context, ids, request.TagIds, cancellationToken),
        BulkChange.RemoveTags => RemoveTagsAsync(context, ids, request.TagIds, cancellationToken),
        BulkChange.MarkAsTransfer => DecideTransfersAsync(context, ids, "marked as transfers",
            TransferDecisions.MarkAsTransfer, cancellationToken),
        BulkChange.MarkNotATransfer => DecideTransfersAsync(context, ids, "marked as not transfers",
            TransferDecisions.MarkNotATransfer, cancellationToken),
        BulkChange.PayBill => PayBillAsync(context, ids, request.BillId, cancellationToken),
        BulkChange.PayDebt => PayDebtAsync(context, ids, request.DebtId, cancellationToken),
        BulkChange.PayIntoAsset => PayIntoAssetAsync(context, ids, request.AssetId,
            AssetCosts.ToDomain(request.AssetKind), cancellationToken),
        BulkChange.ExpectMoneyBack => ExpectMoneyBackAsync(context, ids, request.From, cancellationToken),
        BulkChange.BelongTo => BelongToAsync(context, ids, request.HouseholdMemberId, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(request), request.Change, null)
    };

    /// <summary>
    /// The transactions the change is for, those chosen or every one the filter matches in the user's view.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="request">The change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Guid>> TargetIdsAsync(FinanceTrackerContext context, ChangeTransactions request,
        CancellationToken cancellationToken)
    {
        if (request.Filter is not { } filter)
        {
            return request.TransactionIds.Distinct().ToList();
        }

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        Dictionary<Guid, string> customTags = await TagNames.LoadAsync(context, view, cancellationToken);

        List<TransactionFacts> matching = await MatchingTransactions.ReadAsync(context, UserId, view, filter,
            customTags, _timeProvider.LocalTimeZone, cancellationToken);

        return matching.Select(static x => x.Id).ToList();
    }

    /// <summary>
    /// Those of <paramref name="ids"/> the user can change, their own or on an account shared with them with changes
    /// allowed, tracked to change.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankTransaction>> ChangeableAsync(FinanceTrackerContext context, List<Guid> ids,
        CancellationToken cancellationToken)
    {
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        return await context.BankTransactions.ChangeableIn(changeable)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Adds the tags to each transaction that isn't split, whose parts take tags instead.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    private async Task<int> AddTagsAsync(FinanceTrackerContext context, List<Guid> ids,
        IReadOnlyList<Guid> tagIds, CancellationToken cancellationToken)
    {
        List<Guid> sharedWithThem = await TransactionTags.SharedWithAsync(context, UserId, cancellationToken);
        List<CustomClassification> tags = await UsableTagsAsync(context, tagIds, sharedWithThem, cancellationToken);

        List<BankTransaction> transactions = (await ChangeableAsync(context, ids, cancellationToken))
            .Where(static x => !x.IsSplit)
            .ToList();

        DateTime now = _timeProvider.UtcNow;

        foreach (BankTransaction transaction in transactions)
        {
            await TransactionTags.AddAsync(context, UserId, transaction, tags, sharedWithThem, now,
                cancellationToken);
        }

        await SaveAsync(context, "tagged", transactions.Count, cancellationToken);

        return transactions.Count;
    }

    /// <summary>
    /// Takes the tags off each transaction that has them and isn't split.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    private async Task<int> RemoveTagsAsync(FinanceTrackerContext context, List<Guid> ids,
        IReadOnlyList<Guid> tagIds, CancellationToken cancellationToken)
    {
        List<Guid> sharedWithThem = await TransactionTags.SharedWithAsync(context, UserId, cancellationToken);

        List<Guid> usable = (await UsableTagsAsync(context, tagIds, sharedWithThem, cancellationToken))
            .ConvertAll(static x => x.Id);

        List<BankTransaction> transactions = await ChangeableAsync(context, ids, cancellationToken);

        int changed = 0;

        foreach (BankTransaction transaction in transactions.Where(static x => !x.IsSplit))
        {
            if (TransactionTags.Remove(context, UserId, transaction, usable))
            {
                changed++;
            }
        }

        await SaveAsync(context, "untagged", changed, cancellationToken);

        return changed;
    }

    /// <summary>
    /// The tags asked for, all of which the user must be able to use.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="sharedWithThem">The tags shared with the user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">One isn't theirs or shared with them.</exception>
    private async Task<List<CustomClassification>> UsableTagsAsync(FinanceTrackerContext context,
        IReadOnlyList<Guid> tagIds, List<Guid> sharedWithThem, CancellationToken cancellationToken)
    {
        List<Guid> wanted = tagIds.Distinct().ToList();

        List<CustomClassification> tags = await TransactionTags.UsableAsync(context, UserId, wanted,
            sharedWithThem, cancellationToken);

        if (tags.Count != wanted.Count)
        {
            throw new NotFoundException("A tag the user can't use was asked for.");
        }

        return tags;
    }

    /// <summary>
    /// Records the user's transfer answer on each transaction and the other half of its pair, then matches again
    /// around them for each owner.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="action">What the user decided, for the log.</param>
    /// <param name="decide">Records it on a transaction and its other half.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    private async Task<int> DecideTransfersAsync(FinanceTrackerContext context, List<Guid> ids, string action,
        Action<BankTransaction, BankTransaction?, DateTime> decide, CancellationToken cancellationToken)
    {
        List<BankTransaction> transactions = await ChangeableAsync(context, ids, cancellationToken);
        Dictionary<Guid, HashSet<Guid>> affectedByOwner = [];
        DateTime now = _timeProvider.UtcNow;

        foreach (BankTransaction transaction in transactions)
        {
            HashSet<Guid> affected = AffectedFor(affectedByOwner, transaction.UserId);
            affected.Add(transaction.Id);

            if (transaction.Transfer?.PartnerTransactionId is { } before)
            {
                affected.Add(before);
            }

            BankTransaction? partner = await TransferDecisions.PartnerAsync(context, transaction, cancellationToken);
            decide(transaction, partner, now);
            context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
        }

        await SaveAsync(context, action, transactions.Count, cancellationToken);

        foreach ((Guid ownerId, HashSet<Guid> affected) in affectedByOwner)
        {
            await TransferDecisions.MatchAroundAsOwnerAsync(UserId, ownerId, affected, _transferMatchingService,
                _serviceScopeFactory, cancellationToken);
        }

        return transactions.Count;
    }

    /// <summary>
    /// The transactions an owner's transfers are matched again around, started when first asked for.
    /// </summary>
    /// <param name="affectedByOwner">Each owner's so far.</param>
    /// <param name="ownerId">The owner.</param>
    private static HashSet<Guid> AffectedFor(Dictionary<Guid, HashSet<Guid>> affectedByOwner, Guid ownerId)
    {
        if (!affectedByOwner.TryGetValue(ownerId, out HashSet<Guid>? affected))
        {
            affected = [];
            affectedByOwner[ownerId] = affected;
        }

        return affected;
    }

    /// <summary>
    /// Says each transaction pays the bill, or no bill.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="billId">The bill, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    /// <exception cref="NotFoundException">The user can't see the bill.</exception>
    private async Task<int> PayBillAsync(FinanceTrackerContext context, List<Guid> ids, Guid? billId,
        CancellationToken cancellationToken)
    {
        VisibleItem<DomainBill>? bill = null;

        if (billId is { } id)
        {
            AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);

            bill = (await SharedBills.ForAsync(context, UserId, all, cancellationToken))
                   .SingleOrDefault(x => x.Item.Id == id)
                   ?? throw new NotFoundException($"No bill {id} the user can see was found.");
        }

        List<BankTransaction> transactions = await ChangeableAsync(context, ids, cancellationToken);
        DateTime now = _timeProvider.UtcNow;

        foreach (BankTransaction transaction in transactions)
        {
            await BillPayments.PayAsync(context, UserId, transaction, bill, now, cancellationToken);
        }

        await SaveAsync(context, "set the bill paid by", transactions.Count, cancellationToken);

        return transactions.Count;
    }

    /// <summary>
    /// Says each transaction pays off the debt, or no debt.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="debtId">The debt, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    /// <exception cref="NotFoundException">The user can't see the debt.</exception>
    private async Task<int> PayDebtAsync(FinanceTrackerContext context, List<Guid> ids, Guid? debtId,
        CancellationToken cancellationToken)
    {
        VisibleItem<DomainDebt>? debt = null;

        if (debtId is { } id)
        {
            AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);

            debt = (await SharedDebts.ForAsync(context, UserId, all, cancellationToken))
                   .SingleOrDefault(x => x.Item.Id == id)
                   ?? throw new NotFoundException($"No debt {id} the user can see was found.");
        }

        List<BankTransaction> transactions = await ChangeableAsync(context, ids, cancellationToken);
        DateTime now = _timeProvider.UtcNow;

        foreach (BankTransaction transaction in transactions)
        {
            await DebtPayments.PayAsync(context, UserId, transaction, debt, now, cancellationToken);
        }

        await SaveAsync(context, "set the debt paid by", transactions.Count, cancellationToken);

        return transactions.Count;
    }

    /// <summary>
    /// Says each transaction paid money into the asset or took it out, or is for no asset.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="assetId">The asset, null for none.</param>
    /// <param name="kind">Whether each changes the asset's value or is a cost of owning it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    /// <exception cref="NotFoundException">The user can't change the asset.</exception>
    private async Task<int> PayIntoAssetAsync(FinanceTrackerContext context, List<Guid> ids, Guid? assetId,
        DomainAssetLinkKind kind, CancellationToken cancellationToken)
    {
        // Linking moves its value, so only one they can change
        VisibleItem<DomainAsset>? asset = null;

        if (assetId is { } id)
        {
            asset = (await SharedAssets.ForAsync(context, UserId, justMe: false, cancellationToken))
                    .SingleOrDefault(x => x.Item.Id == id && x.CanChange)
                    ?? throw new NotFoundException($"No asset {id} the user can change was found.");
        }

        List<BankTransaction> transactions = await ChangeableAsync(context, ids, cancellationToken);
        DateTime now = _timeProvider.UtcNow;

        foreach (BankTransaction transaction in transactions)
        {
            await AssetPayments.PayAsync(context, UserId, transaction, asset, now, kind, cancellationToken);
        }

        await SaveAsync(context, "set the asset paid into by", transactions.Count, cancellationToken);

        return transactions.Count;
    }

    /// <summary>
    /// Expects each payment's whole amount back. Money in isn't expected back. It's the user's own expectation, so
    /// payments they can only see count too, as with one payment.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="from">Who from, null when it isn't said.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    private async Task<int> ExpectMoneyBackAsync(FinanceTrackerContext context, List<Guid> ids, string? from,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        // Amounts are encrypted, so payments are told apart once read
        List<BankTransaction> payments = (await context.BankTransactions.InView(view).AsNoTracking()
                .Where(x => ids.Contains(x.Id))
                .ToListAsync(cancellationToken))
            .Where(static x => x.Amount < 0)
            .ToList();

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        string? who = string.IsNullOrWhiteSpace(from) ? null : from.Trim();

        foreach (BankTransaction payment in payments)
        {
            await MoneyExpectations.ExpectAsync(context, UserId, payment, amount: null, who, dueOn: null, timeZone,
                cancellationToken);
        }

        await SaveAsync(context, "expected money back for", payments.Count, cancellationToken);

        // Some may already have come in, e.g. refunds marked after they arrived
        await MoneyBackWatch.TickOffWhatCameAsync(context, UserId, timeZone, cancellationToken);

        return payments.Count;
    }

    /// <summary>
    /// Says who in the household each of the user's own transactions belongs to. Only the account's owner can, so
    /// those on accounts shared with them are left as they are, as with one transaction.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ids">The transactions.</param>
    /// <param name="householdMemberId">One of the user's household members, null for the household as a whole.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many it changed.</returns>
    /// <exception cref="NotFoundException">The member isn't in the user's household.</exception>
    private async Task<int> BelongToAsync(FinanceTrackerContext context, List<Guid> ids, Guid? householdMemberId,
        CancellationToken cancellationToken)
    {
        if (householdMemberId is { } memberId &&
            !await context.HouseholdMembers.AnyAsync(x => x.Id == memberId && x.UserId == UserId, cancellationToken))
        {
            throw new NotFoundException($"No household member {memberId} the user can see was found.");
        }

        List<BankTransaction> own = (await ChangeableAsync(context, ids, cancellationToken))
            .Where(x => x.UserId == UserId)
            .ToList();

        foreach (BankTransaction transaction in own)
        {
            transaction.BelongTo(householdMemberId);
        }

        await SaveAsync(context, "set who they belong to for", own.Count, cancellationToken);

        return own.Count;
    }

    /// <summary>
    /// Saves everything at once and logs it.
    /// </summary>
    /// <param name="context">The context to save.</param>
    /// <param name="action">What the user did, e.g. <c>tagged</c>.</param>
    /// <param name="count">How many transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task SaveAsync(FinanceTrackerContext context, string action, int count,
        CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedMany(UserId, action, count, Entity);
    }
}
