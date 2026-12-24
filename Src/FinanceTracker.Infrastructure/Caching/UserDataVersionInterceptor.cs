using System.Data.Common;
using System.Runtime.CompilerServices;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// Moves the data version on for every user whose rows a save adds, changes or deletes, so results cached from their
/// data are never read again. A row with no user of its own counts for the tracked row it belongs to, and failing
/// that for everyone.
/// </summary>
/// <remarks>
/// Versions move after the save, never before, so a result read from the old data can't be cached under the new
/// version. Inside a transaction they move again when it commits, as other connections only see the change then.
/// </remarks>
/// <param name="versions">The versions to move on.</param>
public sealed class UserDataVersionInterceptor(IUserDataVersions versions)
    : ISaveChangesInterceptor, IDbTransactionInterceptor
{
    private static readonly string UserIdProperty = nameof(IUserOwned.UserId);

    // The owners of each context's changes, from saving until they're applied
    private readonly ConditionalWeakTable<DbContext, ChangedOwners> _pending = new();

    /// <inheritdoc/>
    public InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);

        return result;
    }

    /// <inheritdoc/>
    public ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);

        return result;
    }

    /// <inheritdoc/>
    public ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public void SaveChangesFailed(DbContextErrorEventData eventData) => NotSaved(eventData.Context);

    /// <inheritdoc/>
    public Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        NotSaved(eventData.Context);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void SaveChangesCanceled(DbContextEventData eventData) => NotSaved(eventData.Context);

    /// <inheritdoc/>
    public Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        NotSaved(eventData.Context);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        Apply(eventData.Context);

    /// <inheritdoc/>
    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) =>
        Forget(eventData.Context);

    /// <inheritdoc/>
    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Forget(eventData.Context);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Notes the owners of every row about to be saved.
    /// </summary>
    /// <param name="context">The context being saved.</param>
    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        ChangedOwners owners = _pending.GetOrCreateValue(context);

        foreach (EntityEntry entry in context.ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                AddOwnersOf(entry, owners);
            }
        }
    }

    /// <summary>
    /// Moves the versions on after a save, keeping the owners to move on again when a transaction commits.
    /// </summary>
    /// <param name="context">The context that was saved.</param>
    private void Saved(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out ChangedOwners? owners))
        {
            return;
        }

        MoveOn(owners);

        if (context.Database.CurrentTransaction is null)
        {
            _pending.Remove(context);
        }
    }

    /// <summary>
    /// Drops the owners of a save that didn't happen, unless a transaction holds earlier saves.
    /// </summary>
    /// <param name="context">The context whose save failed or was cancelled.</param>
    private void NotSaved(DbContext? context)
    {
        if (context is not null && context.Database.CurrentTransaction is null)
        {
            _pending.Remove(context);
        }
    }

    /// <summary>
    /// Moves the versions on once a transaction's saves are visible to everyone.
    /// </summary>
    /// <param name="context">The context whose transaction committed.</param>
    private void Apply(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out ChangedOwners? owners))
        {
            return;
        }

        MoveOn(owners);
        _pending.Remove(context);
    }

    /// <summary>
    /// Drops the owners of a transaction that was rolled back.
    /// </summary>
    /// <param name="context">The context whose transaction rolled back.</param>
    private void Forget(DbContext? context)
    {
        if (context is not null)
        {
            _pending.Remove(context);
        }
    }

    /// <summary>
    /// Moves on the version of each owner, or everyone's.
    /// </summary>
    /// <param name="owners">Whose data changed.</param>
    private void MoveOn(ChangedOwners owners)
    {
        if (owners.Everyone)
        {
            versions.ChangedForEveryone();
        }

        foreach (Guid userId in owners.UserIds)
        {
            versions.Changed(userId);
        }
    }

    /// <summary>
    /// Adds the user a row belongs to, through its tracked parent when it has no user of its own, or everyone when
    /// neither says.
    /// </summary>
    /// <param name="entry">The changed row.</param>
    /// <param name="owners">Where to add them.</param>
    private static void AddOwnersOf(EntityEntry entry, ChangedOwners owners)
    {
        if (TryAddOwnUser(entry, owners))
        {
            return;
        }

        foreach (ReferenceEntry reference in entry.References)
        {
            if (reference.TargetEntry is { } parent && TryAddOwnUser(parent, owners))
            {
                return;
            }
        }

        owners.Everyone = true;
    }

    /// <summary>
    /// Adds the row's own user, before and after the change, when it has one.
    /// </summary>
    /// <param name="entry">The row.</param>
    /// <param name="owners">Where to add them.</param>
    /// <returns>Whether the row has a user of its own.</returns>
    private static bool TryAddOwnUser(EntityEntry entry, ChangedOwners owners)
    {
        if (entry.Entity is FinanceTrackerUser user)
        {
            owners.UserIds.Add(user.Id);

            return true;
        }

        IProperty? userId = entry.Metadata.FindProperty(UserIdProperty);

        if (userId is null || userId.ClrType != typeof(Guid))
        {
            return false;
        }

        PropertyEntry property = entry.Property(userId);

        if (property.CurrentValue is Guid current)
        {
            owners.UserIds.Add(current);
        }

        if (entry.State != EntityState.Added && property.OriginalValue is Guid original)
        {
            owners.UserIds.Add(original);
        }

        return true;
    }
}
