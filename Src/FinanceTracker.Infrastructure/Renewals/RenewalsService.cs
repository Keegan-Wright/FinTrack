using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;
using DomainRenewal = FinanceTracker.Domain.Renewals.Renewal;

namespace FinanceTracker.Infrastructure.Renewals;

/// <inheritdoc cref="IRenewalsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IRenewalsService>]
public sealed class RenewalsService : ServiceBase<RenewalsService>, IRenewalsService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IDocumentFileStore _documentFileStore;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    /// <param name="accountScope">The accounts the user sees, for the bills they see.</param>
    /// <param name="documentFileStore">Keeps the documents' files, deleted with a renewal.</param>
    public RenewalsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<RenewalsService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, IDocumentFileStore documentFileStore)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _documentFileStore = documentFileStore;
    }

    /// <inheritdoc/>
    public async Task<List<Renewal>> GetRenewalsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them whichever view they chose, as with assets
        List<VisibleItem<DomainRenewal>> renewals = await SharedRenewals.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        List<Renewal> contracts = await ToContractsAsync(context, renewals, cancellationToken);

        return contracts.OrderBy(static x => x.RenewsOn)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<Renewal> GetRenewalAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainRenewal> visible = await SharedRenewals.VisibleAsync(context, UserId, id,
            mustChange: false, cancellationToken);

        return (await ToContractsAsync(context, [visible], cancellationToken))[0];
    }

    /// <inheritdoc/>
    public async Task<Renewal> AddRenewalAsync(SaveRenewal renewal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainRenewal added = new(UserId, renewal.Name, RenewalMapper.ToDomain(renewal.Kind), renewal.RenewsOn);
        await ApplyAsync(context, added, renewal, cancellationToken);
        context.Renewals.Add(added);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "created", "renewal", added.Id);

        return (await ToContractsAsync(context, [new VisibleItem<DomainRenewal>(added, null, true)],
            cancellationToken))[0];
    }

    /// <inheritdoc/>
    public async Task<Renewal> UpdateRenewalAsync(Guid id, SaveRenewal renewal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed
        VisibleItem<DomainRenewal> visible = await SharedRenewals.VisibleAsync(context, UserId, id,
            mustChange: true, cancellationToken);

        DomainRenewal updated = await context.Renewals.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.Renewal, SharedChange.Changed);

        updated.Rename(renewal.Name);
        updated.ChangeKind(RenewalMapper.ToDomain(renewal.Kind));
        await ApplyAsync(context, updated, renewal, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "updated", "renewal", id);

        return (await ToContractsAsync(context, [visible with { Item = updated }], cancellationToken))[0];
    }

    /// <inheritdoc/>
    public async Task<Renewal> RenewAsync(Guid id, RenewRenewal renew, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(renew);

        if (renew.RenewedOn > _timeProvider.Today)
        {
            throw new DomainRuleException("The day it was renewed can't be after today.");
        }

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainRenewal> visible = await SharedRenewals.VisibleAsync(context, UserId, id,
            mustChange: true, cancellationToken);

        DomainRenewal renewed = await context.Renewals.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, renewed, SharedThing.Renewal, SharedChange.Changed);
        renewed.Renew(renew.RenewedOn);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "renewed", "renewal", id);

        return (await ToContractsAsync(context, [visible with { Item = renewed }], cancellationToken))[0];
    }

    /// <inheritdoc/>
    public async Task DeleteRenewalAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Only its owner deletes it. Its shares and documents go with it, so nothing points at it
        DomainRenewal renewal = await context.Renewals.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "renewal", cancellationToken);

        List<Share> shares = await context.Shares
            .Where(x => x.UserId == UserId && x.ItemType == ShareItemType.Renewal && x.ItemId == id)
            .ToListAsync(cancellationToken);

        context.Shares.RemoveRange(shares);

        List<Document> documents = await context.Documents
            .Where(x => x.RenewalId == id)
            .ToListAsync(cancellationToken);

        context.Documents.RemoveRange(documents);
        context.Renewals.Remove(renewal);
        await context.SaveChangesAsync(cancellationToken);

        // After the documents are gone, so a file is never missing for a document still there
        foreach (Document document in documents)
        {
            _documentFileStore.Delete(document.Id);
        }

        Logger.LogChanged(UserId, "deleted", "renewal", id);
    }

    /// <summary>
    /// Gives <paramref name="renewal"/> everything in <paramref name="saved"/> but its name and kind, checking the
    /// bill and asset it links to are ones the user and its owner both see.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="renewal">The renewal, tracked.</param>
    /// <param name="saved">What the user entered.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task ApplyAsync(FinanceTrackerContext context, DomainRenewal renewal, SaveRenewal saved,
        CancellationToken cancellationToken)
    {
        renewal.Describe(saved.Provider, saved.Reference, saved.Notes);
        renewal.Schedule(saved.RenewsOn, saved.RenewEveryMonths, saved.RemindDaysBefore);
        await LinkBillAsync(context, renewal, saved.BillId, cancellationToken);
        await LinkAssetAsync(context, renewal, saved.AssetId, cancellationToken);

        await HouseholdBelonging.BelongToAsync(context, renewal, UserId, saved.BelongsToHouseholdMemberId,
            cancellationToken);
    }

    /// <summary>
    /// Links <paramref name="renewal"/> to bill <paramref name="billId"/>, one the user sees, or unlinks it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="renewal">The renewal, tracked.</param>
    /// <param name="billId">The bill, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user doesn't see the bill.</exception>
    private async Task LinkBillAsync(FinanceTrackerContext context, DomainRenewal renewal, Guid? billId,
        CancellationToken cancellationToken)
    {
        if (billId is not { } id)
        {
            renewal.PaidBy(null);

            return;
        }

        if (id == renewal.BillId)
        {
            return;
        }

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        List<VisibleItem<Bill>> bills = await SharedBills.ForAsync(context, UserId, view, cancellationToken);
        Bill? bill = bills.Select(static x => x.Item).SingleOrDefault(x => x.Id == id);

        if (bill is null)
        {
            throw new NotFoundException($"No bill {id} the user sees was found.");
        }

        renewal.PaidBy(bill);
    }

    /// <summary>
    /// Links <paramref name="renewal"/> to asset <paramref name="assetId"/>, one the user and the renewal's owner
    /// both see, or unlinks it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="renewal">The renewal, tracked.</param>
    /// <param name="assetId">The asset, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">Either doesn't see the asset.</exception>
    private async Task LinkAssetAsync(FinanceTrackerContext context, DomainRenewal renewal, Guid? assetId,
        CancellationToken cancellationToken)
    {
        if (assetId is not { } id)
        {
            renewal.For(null);

            return;
        }

        if (id == renewal.AssetId)
        {
            return;
        }

        await SharedAssets.EnsureBothSeeAsync(context, UserId, renewal.UserId, id, cancellationToken);
        DomainAsset asset = await context.Assets.AsNoTracking().SingleAsync(x => x.Id == id, cancellationToken);
        renewal.For(asset);
    }

    /// <summary>
    /// <paramref name="renewals"/> as the API returns them, with the names of the bills and assets they link to and
    /// how many documents each has.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="renewals">The renewals.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Renewal>> ToContractsAsync(FinanceTrackerContext context,
        List<VisibleItem<DomainRenewal>> renewals, CancellationToken cancellationToken)
    {
        if (renewals.Count == 0)
        {
            return [];
        }

        List<Guid> ids = renewals.Select(static x => x.Item.Id).ToList();

        Dictionary<Guid, int> documentCounts = await context.Documents.AsNoTracking()
            .Where(x => x.RenewalId != null && ids.Contains(x.RenewalId.Value))
            .GroupBy(static x => x.RenewalId!.Value)
            .Select(static x => new { Id = x.Key, Count = x.Count() })
            .ToDictionaryAsync(static x => x.Id, static x => x.Count, cancellationToken);

        Dictionary<Guid, string> names = await LinkedNamesAsync(context, cancellationToken);
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        DateOnly today = _timeProvider.Today;

        return renewals
            .Select(x => RenewalMapper.ToContract(x, today, names, documentCounts.GetValueOrDefault(x.Item.Id),
                HouseholdBelonging.IsInView(x.Item, view, x.IsOwn)))
            .ToList();
    }

    /// <summary>
    /// The names of the bills and assets the user sees, by id. Names are encrypted, so they're read and decrypted.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> LinkedNamesAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        List<VisibleItem<Bill>> bills = await SharedBills.ForAsync(context, UserId, view, cancellationToken);

        List<VisibleItem<DomainAsset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        Dictionary<Guid, string> names = [];

        foreach (VisibleItem<Bill> bill in bills)
        {
            names[bill.Item.Id] = bill.Item.Name;
        }

        foreach (VisibleItem<DomainAsset> asset in assets)
        {
            names[asset.Item.Id] = asset.Item.Name;
        }

        return names;
    }
}
