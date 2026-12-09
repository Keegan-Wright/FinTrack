using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Asset = FinanceTracker.Contracts.Assets.Asset;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;

namespace FinanceTracker.Infrastructure.Assets;

/// <inheritdoc cref="IAssetsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAssetsService>]
public class AssetsService : ServiceBase<AssetsService>, IAssetsService
{
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    public AssetsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<AssetsService> logger,
        TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Asset> GetAssetsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Names are encrypted, so they're ordered once decrypted
        List<DomainAsset> assets = await context.Assets.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        DateOnly today = _timeProvider.Today;

        foreach (DomainAsset asset in assets.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            yield return AssetMapper.ToContract(asset, today);
        }
    }

    /// <inheritdoc/>
    public async Task<Asset> GetAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainAsset asset = await context.Assets.OwnedBy(UserId).AsNoTracking()
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);

        return AssetMapper.ToContract(asset, _timeProvider.Today);
    }

    /// <inheritdoc/>
    public async Task<Asset> AddAssetAsync(NewAsset asset, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        EnsureNotAfterToday(asset.ValuedOn, today);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureNameIsFreeAsync(context, asset.Name, exceptId: null, cancellationToken);
        DomainAsset added = new(UserId, asset.Name, AssetMapper.ToDomain(asset.Kind), asset.Value, asset.ValuedOn,
            asset.RemindEveryMonths);

        context.Assets.Add(added);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Asset, asset.Name, cancellationToken);
        Logger.LogChanged(UserId, "created", "asset", added.Id);

        return AssetMapper.ToContract(added, today);
    }

    /// <inheritdoc/>
    public async Task<Asset> UpdateAssetAsync(Guid id, SaveAsset asset, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainAsset updated = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);

        await EnsureNameIsFreeAsync(context, asset.Name, id, cancellationToken);
        updated.Rename(asset.Name);
        updated.ChangeKind(AssetMapper.ToDomain(asset.Kind));
        updated.ChangeReminder(asset.RemindEveryMonths);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Asset, asset.Name, cancellationToken);
        Logger.LogChanged(UserId, "updated", "asset", id);

        return AssetMapper.ToContract(updated, _timeProvider.Today);
    }

    /// <inheritdoc/>
    public async Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainAsset asset = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);
        context.Assets.Remove(asset);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "deleted", "asset", id);
    }

    /// <inheritdoc/>
    public async Task<Asset> SetValueAsync(Guid id, SetAssetValue value, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        EnsureNotAfterToday(value.On, today);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainAsset asset = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);
        asset.SetValue(value.On, value.Value);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "valued", "asset", id);
        return AssetMapper.ToContract(asset, today);
    }

    /// <inheritdoc/>
    public async Task<Asset> RemoveValueAsync(Guid id, DateOnly on, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainAsset asset = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "asset", cancellationToken);
        if (!asset.RemoveValue(on))
        {
            throw new NotFoundException($"Asset {id} has no value for {on:yyyy-MM-dd}.");
        }

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "removed a value from", "asset", id);
        return AssetMapper.ToContract(asset, _timeProvider.Today);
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
    /// Throws when another of the user's assets is called <paramref name="name"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="name">The asset's name.</param>
    /// <param name="exceptId">The one being renamed, which can keep its own name, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">Another of the user's assets is called <paramref name="name"/>.</exception>
    private async Task EnsureNameIsFreeAsync(FinanceTrackerContext context, string name, Guid? exceptId,
        CancellationToken cancellationToken)
    {
        List<DomainAsset> existing = await context.Assets.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        NameCheck.EnsureFree(existing.Select(static x => (x.Id, x.Name)), name, exceptId, NameTakenException.Asset);
    }
}
