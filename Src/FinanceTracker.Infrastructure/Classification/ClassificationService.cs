using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Classification;

/// <inheritdoc cref="IClassificationService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IClassificationService>]
public class ClassificationService : ServiceBase<ClassificationService>, IClassificationService
{
    private readonly IAccountScope _accountScope;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    /// <param name="timeProvider">The clock.</param>
    public ClassificationService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ClassificationService> logger,
        IAccountScope accountScope, TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Contracts.Classifications.Classification> GetAllCustomClassificationsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        List<CustomClassification> own = await context.CustomClassifications.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (CustomClassification classification in own)
        {
            yield return new Contracts.Classifications.Classification
            {
                Tag = classification.Tag, ClassificationId = classification.Id, Group = ToContract(classification.Group)
            };
        }

        // Those another person chose to share with them, which they can use too
        foreach ((CustomClassification classification, string sharedBy, bool canChange) in
                 await SharedWithThemAsync(context, cancellationToken))
        {
            yield return new Contracts.Classifications.Classification
            {
                Tag = classification.Tag,
                ClassificationId = classification.Id,
                SharedBy = sharedBy,
                CanChange = canChange,
                Group = ToContract(classification.Group)
            };
        }
    }

    /// <inheritdoc/>
    public async Task<GetClassification> GetClassificationAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<Guid> shared = ChosenSharedIds(context);
        CustomClassification classification = await context.CustomClassifications.AsNoTracking()
            .Where(x => x.UserId == UserId || shared.Contains(x.Id))
            .SingleOrNotFoundAsync(x => x.Id == id, "tag", cancellationToken);

        return new GetClassification { Tag = classification.Tag, ClassificationId = classification.Id };
    }

    /// <inheritdoc/>
    public async Task<Contracts.Classifications.Classification> AddCustomClassificationAsync(
        AddClassifications classification,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureTagIsFreeAsync(context, UserId, classification.Tag, null, cancellationToken);

        CustomClassification newClassification = new(UserId, classification.Tag);
        context.CustomClassifications.Add(newClassification);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Tag, classification.Tag,
            cancellationToken);
        Logger.LogChanged(UserId, "created", "tag", newClassification.Id);

        return ToContract(newClassification);
    }

    /// <inheritdoc/>
    public async Task<Contracts.Classifications.Classification> RenameCustomClassificationAsync(Guid id,
        RenameClassification request, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Kept apart from its owner's other tags
        CustomClassification classification = await ChangeableAsync(context, id, cancellationToken);
        context.RecordSharedChange(UserId, classification, SharedThing.Tag, SharedChange.Changed);
        await EnsureTagIsFreeAsync(context, classification.UserId, request.Tag, id, cancellationToken);
        classification.Rename(request.Tag);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Tag, request.Tag, cancellationToken);
        Logger.LogChanged(UserId, "renamed", "tag", id);

        return ToContract(classification);
    }

    /// <inheritdoc/>
    public async Task<Contracts.Classifications.Classification> ChangeTagGroupAsync(Guid id, ChangeTagGroup request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        CustomClassification classification = await ChangeableAsync(context, id, cancellationToken);
        context.RecordSharedChange(UserId, classification, SharedThing.Tag, SharedChange.Changed);
        classification.ChangeGroup(ToDomain(request.Group));

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "grouped", "tag", id);

        return ToContract(classification);
    }

    /// <inheritdoc/>
    public async Task<Contracts.Classifications.TagGroupSplit> GetTagGroupSplitAsync(
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        return await TagGroupSplits.ReadAsync(context, UserId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Contracts.Classifications.TagGroupSplit> ChangeTagGroupSplitAsync(
        Contracts.Classifications.TagGroupSplit request, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);
        Domain.Classifications.TagGroupSplit? split = await context.TagGroupSplits.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (split is null)
        {
            split = new Domain.Classifications.TagGroupSplit(UserId);
            context.TagGroupSplits.Add(split);
        }

        split.Change(request.Needs, request.Wants, request.Savings);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed", "tag group split", split.Id);

        return TagGroupSplits.ToContract(split);
    }

    /// <inheritdoc/>
    public async Task AddCustomClassificationsToTransactionAsync(
        AddCustomClassificationsToTransaction model,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one on an account shared with them with changes allowed, tagged with their own tags or those
        // shared with them. The owner is shared their own, so they see what they're called
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);
        BankTransaction transaction = await context.BankTransactions.ChangeableIn(changeable)
            .SingleOrNotFoundAsync(x => x.Id == model.TransactionId, "transaction", cancellationToken);

        List<Guid> classificationIds = model.Classifications.Select(static x => x.ClassificationId).ToList();
        List<Guid> sharedWithThem = await ChosenSharedIds(context).ToListAsync(cancellationToken);
        List<CustomClassification> classifications = await context.CustomClassifications
            .Where(x => classificationIds.Contains(x.Id) && (x.UserId == UserId || sharedWithThem.Contains(x.Id)))
            .ToListAsync(cancellationToken);

        foreach (CustomClassification classification in classifications)
        {
            transaction.Classify(classification, UserId, sharedWithThem);
            if (classification.UserId == UserId)
            {
                await AnnotationShares.ShareWithOwnerAsync(context, UserId, transaction,
                    ShareItemType.Classification, classification.Id, _timeProvider.UtcNow, cancellationToken);
            }
        }

        context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "tagged", "transaction", model.TransactionId);
    }

    /// <inheritdoc/>
    public async Task RemoveCustomClassificationAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        CustomClassification classificationToRemove = await context.CustomClassifications.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "tag", cancellationToken);

        // Whoever's transaction it's on, they may have let the user tag theirs
        List<BankTransaction> classifiedTransactions = await context.BankTransactions
            .Where(x => x.CustomClassificationIds.Contains(id))
            .ToListAsync(cancellationToken);

        foreach (BankTransaction transaction in classifiedTransactions)
        {
            transaction.RemoveDeletedClassification(id);
        }

        List<Rule> rules = await context.Rules.OwnedBy(UserId).ToListAsync(cancellationToken);
        foreach (Rule rule in rules)
        {
            rule.RemoveTag(id);
        }

        List<Budget> budgets = await context.Budgets.OwnedBy(UserId).ToListAsync(cancellationToken);
        foreach (Budget budget in budgets)
        {
            budget.RemoveTag(id);
        }

        List<SavingsGoal> goals = await context.SavingsGoals.OwnedBy(UserId).ToListAsync(cancellationToken);
        foreach (SavingsGoal goal in goals)
        {
            goal.RemoveTag(id);
        }

        context.CustomClassifications.Remove(classificationToRemove);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "tag", id);
    }

    /// <summary>
    /// One of the user's tags, or one shared with them with changes allowed, tracked.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">The tag's id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">There's no such tag they can change.</exception>
    private async Task<CustomClassification> ChangeableAsync(FinanceTrackerContext context, Guid id,
        CancellationToken cancellationToken)
    {
        IQueryable<Guid> changeable = context.ChosenSharesWith(UserId, ShareItemType.Classification)
            .Where(static x => x.Mode == ShareMode.AllowChanges)
            .Select(static x => x.ItemId);
        return await context.CustomClassifications
            .Where(x => x.UserId == UserId || changeable.Contains(x.Id))
            .SingleOrNotFoundAsync(x => x.Id == id, "tag", cancellationToken);
    }

    /// <summary>
    /// A tag as the API gives it, without who shares it.
    /// </summary>
    /// <param name="classification">The tag.</param>
    private static Contracts.Classifications.Classification ToContract(CustomClassification classification) =>
        new()
        {
            Tag = classification.Tag,
            ClassificationId = classification.Id,
            Group = ToContract(classification.Group)
        };

    /// <param name="group">The group, null for none.</param>
    private static Contracts.Classifications.TagGroup? ToContract(Domain.Classifications.TagGroup? group) =>
        (Contracts.Classifications.TagGroup?)group;

    /// <param name="group">The group, null for none.</param>
    private static Domain.Classifications.TagGroup? ToDomain(Contracts.Classifications.TagGroup? group) =>
        (Domain.Classifications.TagGroup?)group;

    /// <summary>
    /// The tags another person chose to share with the user. A query, to be used inside another.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    private IQueryable<Guid> ChosenSharedIds(FinanceTrackerContext context) =>
        context.ChosenSharesWith(UserId, ShareItemType.Classification).Select(static x => x.ItemId);

    /// <summary>
    /// The tags other people chose to share with the user, each with who shares it and whether they can rename it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<(CustomClassification Tag, string SharedBy, bool CanChange)>> SharedWithThemAsync(
        FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        var shared = await (
                from share in context.ChosenSharesWith(UserId, ShareItemType.Classification)
                join tag in context.CustomClassifications on share.ItemId equals tag.Id
                where tag.UserId == share.UserId
                select new { Tag = tag, share.Mode })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string> names = await SharedChosenItems.OwnerNamesAsync(context,
            shared.Select(static x => x.Tag.UserId).Distinct().ToList(), cancellationToken);
        return shared
            .Select(x => (x.Tag, names.GetValueOrDefault(x.Tag.UserId, string.Empty),
                x.Mode == ShareMode.AllowChanges))
            .ToList();
    }

    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">The owner.</param>
    /// <param name="tag">The tag's name.</param>
    /// <param name="exceptId">The one being renamed, which can keep its own name, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">Another of <paramref name="ownerId"/>'s tags is called
    /// <paramref name="tag"/>.</exception>
    private static async Task EnsureTagIsFreeAsync(FinanceTrackerContext context, Guid ownerId, string tag,
        Guid? exceptId, CancellationToken cancellationToken)
    {
        List<CustomClassification> existing = await context.CustomClassifications.OwnedBy(ownerId).AsNoTracking()
            .ToListAsync(cancellationToken);
        NameCheck.EnsureFree(existing.Select(static x => (x.Id, x.Tag)), tag, exceptId, NameTakenException.Tag);
    }
}
