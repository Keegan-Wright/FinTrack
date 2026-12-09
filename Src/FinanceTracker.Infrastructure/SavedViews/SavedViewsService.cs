using FinanceTracker.Contracts;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.SavedViews;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractSavedView = FinanceTracker.Contracts.SavedViews.SavedView;
using DomainSavedView = FinanceTracker.Domain.SavedViews.SavedView;

namespace FinanceTracker.Infrastructure.SavedViews;

/// <inheritdoc cref="ISavedViewsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISavedViewsService>]
public class SavedViewsService : ServiceBase<SavedViewsService>, ISavedViewsService
{
    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public SavedViewsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SavedViewsService> logger)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
    }

    /// <inheritdoc/>
    public async Task<List<ContractSavedView>> GetSavedViewsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        List<VisibleItem<DomainSavedView>> views = await VisibleViewsAsync(context, cancellationToken);
        HashSet<Guid> pinned = await PinnedAsync(context, cancellationToken);

        // Names are encrypted, so they're ordered once decrypted
        return views
            .Select(x => ToContract(x, pinned.Contains(x.Item.Id)))
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<ContractSavedView> AddSavedViewAsync(SaveSavedView view, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(view);
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        await EnsureNameFreeAsync(context, UserId, view.Name, null, cancellationToken);

        DomainSavedView added = new(UserId, view.Name.Trim(), view.Link);
        context.SavedViews.Add(added);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "added", "saved view", added.Id);
        return ToContract(new VisibleItem<DomainSavedView>(added, null, true), pinned: false);
    }

    /// <inheritdoc/>
    public async Task<ContractSavedView> UpdateSavedViewAsync(Guid id, SaveSavedView view,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(view);
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        VisibleItem<DomainSavedView> visible = await VisibleViewAsync(context, id, mustChange: true,
            cancellationToken);

        // Kept apart from its owner's other views, whoever renames it
        await EnsureNameFreeAsync(context, visible.Item.UserId, view.Name, id, cancellationToken);
        DomainSavedView updated = await context.SavedViews.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.SavedView, SharedChange.Changed);
        updated.Rename(view.Name.Trim());
        updated.ChangeLink(view.Link);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "updated", "saved view", id);

        bool pinned = (await PinnedAsync(context, cancellationToken)).Contains(id);
        return ToContract(visible with { Item = updated }, pinned);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteSavedViewAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        DomainSavedView? view = await context.SavedViews.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (view is null)
        {
            return false;
        }

        // Its pins go with it, and its shares too, so nothing points at it
        List<Share> shares = await context.Shares
            .Where(x => x.UserId == UserId && x.ItemType == ShareItemType.SavedView && x.ItemId == id)
            .ToListAsync(cancellationToken);
        context.Shares.RemoveRange(shares);
        context.SavedViews.Remove(view);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "saved view", id);
        return true;
    }

    /// <inheritdoc/>
    public async Task<ContractSavedView> PinSavedViewAsync(Guid id, bool pinned, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        VisibleItem<DomainSavedView> visible = await VisibleViewAsync(context, id, mustChange: false,
            cancellationToken);
        SavedViewPin? pin = await context.SavedViewPins.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.SavedViewId == id, cancellationToken);

        if (pinned && pin is null)
        {
            context.SavedViewPins.Add(new SavedViewPin(UserId, id));
        }

        if (!pinned && pin is not null)
        {
            context.SavedViewPins.Remove(pin);
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, pinned ? "pinned" : "unpinned", "saved view", id);
        return ToContract(visible, pinned);
    }

    /// <summary>
    /// The user's views and those shared with them. Shared ones show in Just mine too, as their filters only ever
    /// run over what the user can see.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<List<VisibleItem<DomainSavedView>>> VisibleViewsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.SavedViews, UserId, ShareItemType.SavedView, justMine: false,
            cancellationToken);

    /// <summary>
    /// View <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainSavedView>> VisibleViewAsync(FinanceTrackerContext context, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        VisibleItem<DomainSavedView>? found = (await VisibleViewsAsync(context, cancellationToken))
            .SingleOrDefault(x => x.Item.Id == id);
        if (found is null || (mustChange && !found.CanChange))
        {
            throw new NotFoundException($"No saved view {id} the user can see or change was found.");
        }

        return found;
    }

    /// <summary>
    /// The views the user pinned.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<HashSet<Guid>> PinnedAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        List<Guid> pinned = await context.SavedViewPins.OwnedBy(UserId).AsNoTracking()
            .Select(static x => x.SavedViewId)
            .ToListAsync(cancellationToken);
        return pinned.ToHashSet();
    }

    /// <summary>
    /// Throws when another of <paramref name="ownerId"/>'s views is called <paramref name="name"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">Whose views.</param>
    /// <param name="name">The name wanted.</param>
    /// <param name="exceptId">The view being renamed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">The name's taken.</exception>
    private static async Task EnsureNameFreeAsync(FinanceTrackerContext context, Guid ownerId, string name,
        Guid? exceptId, CancellationToken cancellationToken)
    {
        List<DomainSavedView> existing = await context.SavedViews.OwnedBy(ownerId).AsNoTracking()
            .ToListAsync(cancellationToken);
        NameCheck.EnsureFree(existing.Select(static x => (x.Id, x.Name)), name, exceptId,
            NameTakenException.SavedView);
    }

    /// <summary>
    /// A view as the API sends it.
    /// </summary>
    /// <param name="visible">The view, and how the user sees it.</param>
    /// <param name="pinned">Whether the user pinned it.</param>
    private static ContractSavedView ToContract(VisibleItem<DomainSavedView> visible, bool pinned) => new()
    {
        Id = visible.Item.Id,
        Name = visible.Item.Name,
        Link = visible.Item.Link,
        SharedBy = visible.SharedBy,
        CanChange = visible.CanChange,
        IsPinned = pinned
    };
}
