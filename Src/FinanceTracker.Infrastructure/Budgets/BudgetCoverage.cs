using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// How budgets are shared, and the tags and accounts each covers or may cover.
/// </summary>
internal static class BudgetCoverage
{
    /// <summary>
    /// How each of <paramref name="budgets"/> is shared, by budget, with the names of its accounts. Their own is a
    /// household budget once they share it, someone else's always is.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budgets">The budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<Dictionary<Guid, BudgetSharing>> SharingAsync(FinanceTrackerContext context,
        Guid userId, IReadOnlyCollection<VisibleItem<DomainBudget>> budgets, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner = [];
        Dictionary<Guid, BudgetSharing> sharing = [];

        foreach (VisibleItem<DomainBudget> budget in budgets)
        {
            Dictionary<Guid, string> accountNames =
                await AccountNamesAsync(context, userId, budget.Item, labelsByOwner, cancellationToken);

            if (budget.IsOwn)
            {
                bool shared = await SharedChosenItems.IsSharedAsync(context, userId, ShareItemType.Budget,
                    budget.Item.Id, cancellationToken);

                sharing[budget.Item.Id] = new BudgetSharing(null, true, shared, [], [], accountNames, []);
                continue;
            }

            List<Guid> tagIds = budget.Item.TagIds.ToList();

            Dictionary<Guid, string> tagNames = await context.CustomClassifications.AsNoTracking()
                .Where(x => tagIds.Contains(x.Id))
                .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);

            Dictionary<Guid, string> choices = [];
            Dictionary<Guid, string> accountChoices = [];

            if (budget.CanChange)
            {
                choices = await TagChoicesAsync(context, userId, budget.Item, cancellationToken);

                accountChoices = await AccountChoicesAsync(context, userId, budget.Item, labelsByOwner,
                    cancellationToken);
            }

            sharing[budget.Item.Id] = new BudgetSharing(budget.SharedBy, budget.CanChange, true, tagNames, choices,
                accountNames, accountChoices);
        }

        return sharing;
    }

    /// <summary>
    /// The names of <paramref name="budget"/>'s accounts its owner still sees, by id, as the user knows them. One they
    /// can't see is named as private. One that's been removed, or its owner no longer sees, has none.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> AccountNamesAsync(FinanceTrackerContext context,
        Guid userId, DomainBudget budget, Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner,
        CancellationToken cancellationToken)
    {
        if (budget.AccountIds.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, string> owners =
            await LabelsOfAsync(context, budget.UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> users = await LabelsOfAsync(context, userId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> names = [];

        foreach (Guid accountId in budget.AccountIds.Where(owners.ContainsKey))
        {
            names[accountId] = users.GetValueOrDefault(accountId, SharedRules.PrivateAccountName);
        }

        return names;
    }

    /// <summary>
    /// The accounts the user can have <paramref name="budget"/>, someone else's, cover, by id, those both they and its
    /// owner see, and those it already covers that its owner still sees. One they can't see is named as private.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> AccountChoicesAsync(FinanceTrackerContext context,
        Guid userId, DomainBudget budget, Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> users = await LabelsOfAsync(context, userId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> owners =
            await LabelsOfAsync(context, budget.UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> choices = users
            .Where(x => owners.ContainsKey(x.Key))
            .ToDictionary(static x => x.Key, static x => x.Value);

        foreach (Guid accountId in budget.AccountIds.Where(owners.ContainsKey))
        {
            choices.TryAdd(accountId, SharedRules.PrivateAccountName);
        }

        return choices;
    }

    /// <summary>
    /// The accounts the user may give <paramref name="visible"/>, see <see cref="DomainBudget.ReplaceCoverage"/>. Any
    /// they see for their own budget, or those they and its owner both see for someone else's. Those it already
    /// covers stay allowed, so a removed account doesn't stop it being saved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="visible">The budget, as the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<IReadOnlySet<Guid>> AccountChoicesForAsync(FinanceTrackerContext context,
        Guid userId, VisibleItem<DomainBudget> visible, CancellationToken cancellationToken)
    {
        HashSet<Guid> choices = [.. visible.Item.AccountIds];

        if (visible.IsOwn)
        {
            choices.UnionWith((await AccountLabelsAsync(context, userId, cancellationToken)).Keys);

            return choices;
        }

        choices.UnionWith((await AccountChoicesAsync(context, userId, visible.Item, [], cancellationToken)).Keys);

        return choices;
    }

    /// <summary>
    /// <paramref name="userId"/>'s account labels, looked up once per person.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Whose accounts.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> LabelsOfAsync(FinanceTrackerContext context, Guid userId,
        Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner, CancellationToken cancellationToken)
    {
        if (!labelsByOwner.TryGetValue(userId, out Dictionary<Guid, string>? labels))
        {
            labels = await AccountLabelsAsync(context, userId, cancellationToken);
            labelsByOwner[userId] = labels;
        }

        return labels;
    }

    /// <summary>
    /// Every account <paramref name="userId"/> sees, their own and those shared with them, by what they call it, e.g.
    /// <c>Joint · Jane Doe's</c> for someone else's.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Whose accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<Dictionary<Guid, string>> AccountLabelsAsync(FinanceTrackerContext context,
        Guid userId, CancellationToken cancellationToken)
    {
        AccountsInView view = await AccountScope.ResolveAllForAsync(context, userId, cancellationToken);

        return await view.LabelsAsync(context, cancellationToken);
    }

    /// <summary>
    /// The names of <paramref name="accountIds"/> among <paramref name="labels"/>, by id.
    /// </summary>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="labels">What each account the user sees is called, by id.</param>
    internal static Dictionary<Guid, string> NamesOf(IEnumerable<Guid> accountIds, Dictionary<Guid, string> labels) =>
        accountIds.Where(labels.ContainsKey).ToDictionary(static x => x, x => labels[x]);

    /// <summary>
    /// The tags the user can have <paramref name="budget"/>, someone else's, cover, its owner's tags shared with them,
    /// and those it already covers.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> TagChoicesAsync(FinanceTrackerContext context, Guid userId,
        DomainBudget budget, CancellationToken cancellationToken)
    {
        Guid ownerId = budget.UserId;
        List<Guid> onIt = budget.TagIds.ToList();

        IQueryable<Guid> shared = context.ChosenSharesWith(userId, ShareItemType.Classification)
            .Select(static x => x.ItemId);

        return await context.CustomClassifications.AsNoTracking()
            .Where(x => x.UserId == ownerId && (onIt.Contains(x.Id) || shared.Contains(x.Id)))
            .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);
    }

    /// <summary>
    /// The tags the user may give <paramref name="visible"/>. Their own for their own budget, or its owner's tags
    /// shared with them for someone else's, see <see cref="DomainBudget.ReplaceCoverage"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="visible">The budget, as the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<IReadOnlySet<Guid>> TagChoicesForAsync(FinanceTrackerContext context,
        Guid userId, VisibleItem<DomainBudget> visible, CancellationToken cancellationToken)
    {
        if (visible.IsOwn)
        {
            List<Guid> own = await context.CustomClassifications.OwnedBy(userId).Select(static x => x.Id)
                .ToListAsync(cancellationToken);

            return own.ToHashSet();
        }

        Dictionary<Guid, string> shared = await TagChoicesAsync(context, userId, visible.Item, cancellationToken);

        return shared.Keys.ToHashSet();
    }

    /// <summary>
    /// Checks a budget only covers the user's own tags.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">A tag doesn't exist or isn't the user's.</exception>
    internal static async Task EnsureTagsAreTheUsersAsync(FinanceTrackerContext context, Guid userId,
        List<Guid> tagIds, CancellationToken cancellationToken)
    {
        List<Guid> distinct = tagIds.Distinct().ToList();

        int owned = await context.CustomClassifications.OwnedBy(userId)
            .CountAsync(x => distinct.Contains(x.Id), cancellationToken);

        if (owned != distinct.Count)
        {
            throw new DomainRuleException("A budget can only cover the user's own tags.");
        }
    }
}
