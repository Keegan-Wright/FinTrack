using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Asset = FinanceTracker.Contracts.Assets.Asset;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;
using DomainAssetLinkKind = FinanceTracker.Domain.Assets.AssetLinkKind;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Infrastructure.Assets;

/// <inheritdoc cref="IAssetsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAssetsService>]
public class AssetsService : ServiceBase<AssetsService>, IAssetsService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">The accounts the user sees and changes, for the transactions linked to assets.
    /// </param>
    public AssetsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<AssetsService> logger,
        TimeProvider timeProvider, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Asset> GetAssetsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them, whichever view they chose, as with debts. Names are encrypted, so
        // they're ordered once decrypted
        List<VisibleItem<DomainAsset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        List<Asset> contracts = await ToContractsAsync(context, assets, cancellationToken);

        foreach (Asset asset in contracts.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            yield return asset;
        }
    }

    /// <inheritdoc/>
    public async Task<Asset> GetAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainAsset> visible = await VisibleAsync(context, id, mustChange: false, cancellationToken);

        return await ToContractAsync(context, visible, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> AddAssetAsync(NewAsset asset, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        EnsureNotAfterToday(asset.ValuedOn, today);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureNameIsFreeAsync(context, UserId, asset.Name, exceptId: null, cancellationToken);

        DomainAsset added = new(UserId, asset.Name, AssetMapper.ToDomain(asset.Kind), asset.Value, asset.ValuedOn,
            asset.RemindEveryMonths);

        added.ChooseIsa(asset.IsIsa);

        EnsureOwnedSinceNotAfterToday(asset.OwnedSince, today);

        added.ChangeOwnedSince(asset.OwnedSince);
        added.ChangeAddedEachMonth(asset.AddedEachMonth);

        await HouseholdBelonging.BelongToAsync(context, added, UserId, asset.BelongsToHouseholdMemberId,
            cancellationToken);

        context.Assets.Add(added);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Asset, asset.Name, cancellationToken);
        Logger.LogChanged(UserId, "created", "asset", added.Id);

        return await ToContractAsync(context, new VisibleItem<DomainAsset>(added, null, true), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> UpdateAssetAsync(Guid id, SaveAsset asset, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed, kept apart from its owner's other names
        VisibleItem<DomainAsset> visible = await VisibleAsync(context, id, mustChange: true, cancellationToken);
        DomainAsset updated = await context.Assets.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.Asset, SharedChange.Changed);

        await EnsureNameIsFreeAsync(context, updated.UserId, asset.Name, id, cancellationToken);
        updated.Rename(asset.Name);
        updated.ChangeKind(AssetMapper.ToDomain(asset.Kind));

        updated.ChangeReminder(asset.RemindEveryMonths);
        updated.ChooseIsa(asset.IsIsa);

        EnsureOwnedSinceNotAfterToday(asset.OwnedSince, _timeProvider.Today);

        updated.ChangeOwnedSince(asset.OwnedSince);
        updated.ChangeAddedEachMonth(asset.AddedEachMonth);

        await HouseholdBelonging.BelongToAsync(context, updated, UserId, asset.BelongsToHouseholdMemberId,
            cancellationToken);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Asset, asset.Name, cancellationToken);
        Logger.LogChanged(UserId, "updated", "asset", id);

        return await ToContractAsync(context, visible with { Item = updated }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Only its owner deletes it. Its shares go with it, so nothing points at it
        DomainAsset asset = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);

        // Read while it's still shared. Anyone who sees it may have a payday line paying into it, which goes on
        // going elsewhere without it
        List<Guid> people = [.. await SharedAssets.PeopleSeeingAsync(context, [asset], cancellationToken)];

        List<PaydayAllocation> allocations = await context.PaydayAllocations
            .Where(x => people.Contains(x.UserId))
            .ToListAsync(cancellationToken);

        foreach (PaydayAllocation allocation in allocations)
        {
            allocation.RemoveDeletedAsset(id);
        }

        List<Share> shares = await context.Shares
            .Where(x => x.UserId == UserId && x.ItemType == ShareItemType.Asset && x.ItemId == id)
            .ToListAsync(cancellationToken);

        context.Shares.RemoveRange(shares);

        // Whoever's transaction is linked to it, they may have let the user link theirs
        List<BankTransaction> payments = await context.BankTransactions
            .Where(x => x.AssetPayment != null && x.AssetPayment.AssetId == id)
            .ToListAsync(cancellationToken);

        foreach (BankTransaction payment in payments)
        {
            payment.RemoveDeletedAsset(id);
        }

        // Whoever's bill is a cost of it, as with a mortgage on it below
        List<Bill> bills = await context.Bills
            .Where(x => x.AssetId == id)
            .ToListAsync(cancellationToken);

        foreach (Bill bill in bills)
        {
            bill.UnlinkAsset(id);
        }

        // Action ids are inside each rule's JSON, so every rule is checked
        List<Rule> rules = await context.Rules.OwnedBy(UserId).ToListAsync(cancellationToken);
        int rulesChanged = 0;

        foreach (Rule rule in rules)
        {
            if (rule.RemoveAsset(id))
            {
                rulesChanged++;
            }
        }

        // The property is one of their foreign keys, which their integrity tags cover, so they're unlinked here and
        // tagged again rather than left to the database to clear. Whoever's mortgage it is
        List<Debt> mortgages = await context.Debts
            .Where(x => x.PropertyId == id)
            .ToListAsync(cancellationToken);

        foreach (Debt mortgage in mortgages)
        {
            mortgage.UnlinkProperty(id);
        }

        // Whoever's renewal it is, e.g. its insurance, for the same reason
        List<Renewal> renewals = await context.Renewals
            .Where(x => x.AssetId == id)
            .ToListAsync(cancellationToken);

        foreach (Renewal renewal in renewals)
        {
            renewal.UnlinkAsset(id);
        }

        context.Assets.Remove(asset);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogDeletedAsset(UserId, id, payments.Count, rulesChanged);
    }

    /// <inheritdoc/>
    public async Task<Asset> SetValueAsync(Guid id, SetAssetValue value, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        EnsureNotAfterToday(value.On, today);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainAsset> visible = await VisibleAsync(context, id, mustChange: true, cancellationToken);
        DomainAsset asset = await context.Assets.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, asset, SharedThing.Asset, SharedChange.Changed);
        asset.SetValue(value.On, value.Value);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "valued", "asset", id);

        return await ToContractAsync(context, visible with { Item = asset }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Asset> RemoveValueAsync(Guid id, DateOnly on, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainAsset> visible = await VisibleAsync(context, id, mustChange: true, cancellationToken);
        DomainAsset asset = await context.Assets.SingleAsync(x => x.Id == id, cancellationToken);

        if (!asset.RemoveValue(on))
        {
            throw new NotFoundException($"Asset {id} has no value for {on:yyyy-MM-dd}.");
        }

        context.RecordSharedChange(UserId, asset, SharedThing.Asset, SharedChange.Changed);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "removed a value from", "asset", id);

        return await ToContractAsync(context, visible with { Item = asset }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Transaction> PayIntoAssetAsync(Guid transactionId, PayIntoAsset payment,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one on an account shared with them with changes allowed
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.ChangeableIn(changeable)
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);

        // Linking moves its value, so only one they can change. That's their own, or one shared with changes allowed
        VisibleItem<DomainAsset>? asset = null;

        if (payment.AssetId is { } assetId)
        {
            asset = await VisibleAsync(context, assetId, mustChange: true, cancellationToken);
        }

        await AssetPayments.PayAsync(context, UserId, transaction, asset, _timeProvider.UtcNow,
            AssetCosts.ToDomain(payment.Kind), cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "set the asset paid into by", "transaction", transactionId);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        TransactionMapper mapper = await TransactionMapper.LoadAsync(context, view, [transaction],
            _timeProvider.LocalTimeZone, cancellationToken);

        return mapper.ToContract(transaction);
    }

    /// <summary>
    /// <paramref name="visible"/> as the API sends it, with its linked transactions.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="visible">The asset, and how the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Asset> ToContractAsync(FinanceTrackerContext context, VisibleItem<DomainAsset> visible,
        CancellationToken cancellationToken) =>
        (await ToContractsAsync(context, [visible], cancellationToken)).Single();

    /// <summary>
    /// <paramref name="assets"/> as the API sends them. Each one's worth counts every transaction linked to it, and
    /// lists those on accounts the user sees.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assets">The assets, and how the user sees each.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Asset>> ToContractsAsync(FinanceTrackerContext context,
        IReadOnlyList<VisibleItem<DomainAsset>> assets, CancellationToken cancellationToken)
    {
        List<ValuedAsset> valued = await SharedAssets.ValuedAsync(context, assets, _timeProvider.LocalTimeZone,
            cancellationToken);

        List<Guid> ids = assets.Select(static x => x.Item.Id).ToList();
        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);

        Dictionary<Guid, string> accountNames = await context.BankAccounts.InView(all).AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, static x => x.DisplayName, cancellationToken);

        List<BankTransaction> linkedSeen = await context.BankTransactions.InView(all).AsNoTracking()
            .Where(x => x.AssetPayment != null && x.AssetPayment.AssetId != null &&
                        ids.Contains(x.AssetPayment.AssetId.Value))
            .ToListAsync(cancellationToken);

        // The kind is encrypted, so the costs are told apart once read. They're listed with the running costs
        List<BankTransaction> seen = linkedSeen
            .Where(static x => x.AssetPayment!.Kind == DomainAssetLinkKind.Value)
            .ToList();

        List<AssetCostPayment> costs = await AssetCosts.LoadAsync(context, ids, cancellationToken);
        Dictionary<Guid, string> tagNames = await AssetCosts.TagNamesAsync(context, costs, cancellationToken);

        Dictionary<Guid, string> ruleNames = await RuleNamesAsync(context,
            [UserId, .. assets.Select(static x => x.Item.UserId)], linkedSeen, cancellationToken);

        // Dates are encrypted, so they're ordered once decrypted
        ILookup<Guid, AssetPaymentItem> items = seen
            .OrderByDescending(static x => x.OccurredAt)
            .ThenByDescending(static x => x.Id)
            .ToLookup(static x => x.AssetPayment!.AssetId!.Value,
                x => AssetMapper.ToItem(x, accountNames.GetValueOrDefault(x.AccountId) ?? string.Empty,
                    RuleName(ruleNames, x.AssetPayment!.RuleId)));

        // Everyone's costs count, only those on accounts the user sees are listed
        ILookup<Guid, AssetCostPayment> costsByAsset = costs.ToLookup(static x => x.AssetId);

        ILookup<Guid, AssetCostItem> costItems = costs
            .Where(x => accountNames.ContainsKey(x.Transaction.AccountId))
            .OrderByDescending(static x => x.Transaction.OccurredAt)
            .ThenByDescending(static x => x.Transaction.Id)
            .ToLookup(static x => x.AssetId,
                x => AssetCosts.ToItem(x, accountNames[x.Transaction.AccountId],
                    RuleName(ruleNames, x.Transaction.AssetPayment?.RuleId)));

        DateOnly today = _timeProvider.Today;
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        return valued.ConvertAll(x => AssetMapper.ToContract(x, today, items[x.Asset.Id].ToList(), UserId,
            AssetCosts.Build(x, [.. costsByAsset[x.Asset.Id]], tagNames, [.. costItems[x.Asset.Id]], today,
                timeZone),
            HouseholdBelonging.IsInView(x.Asset, view, x.Visible.IsOwn)));
    }

    /// <summary>
    /// The names of the rules that linked any of <paramref name="payments"/>, by id, empty when none did.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="people">Whose rules could have.</param>
    /// <param name="payments">The linked transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> RuleNamesAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> people, List<BankTransaction> payments, CancellationToken cancellationToken)
    {
        if (!payments.Exists(static x => x.AssetPayment?.RuleId is not null))
        {
            return [];
        }

        // Names are encrypted, so they're read whole and decrypted
        List<Rule> rules = await context.Rules.OwnedByAny(people.Distinct().ToList()).AsNoTracking()
            .ToListAsync(cancellationToken);

        return rules.ToDictionary(static x => x.Id, static x => x.Name);
    }

    /// <summary>
    /// The rule's name, null when no rule linked it.
    /// </summary>
    /// <param name="ruleNames">The rules' names, by id.</param>
    /// <param name="ruleId">The rule, null for none.</param>
    private static string? RuleName(Dictionary<Guid, string> ruleNames, Guid? ruleId)
    {
        if (ruleId is not { } id)
        {
            return null;
        }

        return ruleNames.GetValueOrDefault(id);
    }

    /// <summary>
    /// Asset <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainAsset>> VisibleAsync(FinanceTrackerContext context, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        List<VisibleItem<DomainAsset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        VisibleItem<DomainAsset>? found = assets.SingleOrDefault(x => x.Item.Id == id);

        if (found is null || (mustChange && !found.CanChange))
        {
            throw new NotFoundException($"No asset {id} the user can see or change was found.");
        }

        return found;
    }

    /// <summary>
    /// Throws when <paramref name="on"/> is after today, as a value can't be known before then.
    /// </summary>
    /// <param name="on">The value's day.</param>
    /// <param name="today">Today where the user is.</param>
    /// <exception cref="DomainRuleException"><paramref name="on"/> is after today.</exception>
    private static void EnsureNotAfterToday(DateOnly on, DateOnly today)
    {
        if (on > today)
        {
            throw new DomainRuleException("An asset's value can't be for a day after today.");
        }
    }

    /// <summary>
    /// Throws when the day the user got an asset is after today.
    /// </summary>
    /// <param name="ownedSince">The day, null for none.</param>
    /// <param name="today">Today where the user is.</param>
    /// <exception cref="DomainRuleException">It's after today.</exception>
    private static void EnsureOwnedSinceNotAfterToday(DateOnly? ownedSince, DateOnly today)
    {
        if (ownedSince > today)
        {
            throw new DomainRuleException("The day you got it can't be after today.");
        }
    }

    /// <summary>
    /// Throws when another of <paramref name="ownerId"/>'s assets is called <paramref name="name"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">Whose assets.</param>
    /// <param name="name">The asset's name.</param>
    /// <param name="exceptId">The one being renamed, which can keep its own name, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">Another of <paramref name="ownerId"/>'s assets is called
    /// <paramref name="name"/>.</exception>
    private static async Task EnsureNameIsFreeAsync(FinanceTrackerContext context, Guid ownerId, string name,
        Guid? exceptId, CancellationToken cancellationToken)
    {
        List<DomainAsset> existing = await context.Assets.OwnedBy(ownerId).AsNoTracking()
            .ToListAsync(cancellationToken);

        NameCheck.EnsureFree(existing.Select(static x => (x.Id, x.Name)), name, exceptId, NameTakenException.Asset);
    }
}
