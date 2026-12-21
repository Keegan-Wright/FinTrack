using FinanceTracker.Contracts;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using BudgetMove = FinanceTracker.Contracts.Budgets.BudgetMove;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainBudgetMove = FinanceTracker.Domain.Budgeting.BudgetMove;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// Money moved between budgets, as the user sees it.
/// </summary>
internal static class BudgetMoves
{
    /// <summary>
    /// The name a move gives a budget the user can't see.
    /// </summary>
    internal const string HiddenBudgetName = "Another budget";

    /// <summary>
    /// Every move to or from <paramref name="budgetIds"/>, whoever made it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budgetIds">The budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static Task<List<DomainBudgetMove>> OfAsync(FinanceTrackerContext context, List<Guid> budgetIds,
        CancellationToken cancellationToken) =>
        context.BudgetMoves.AsNoTracking()
            .Where(x => budgetIds.Contains(x.FromBudgetId) || budgetIds.Contains(x.ToBudgetId))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// <paramref name="moves"/> as the user sees them, in the order given. A budget they can't see is named as
    /// <see cref="HiddenBudgetName"/>, and someone else's move says whose.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="moves">The moves.</param>
    /// <param name="visible">Every budget the user sees.</param>
    /// <param name="currentMonth">The current month, the only one whose moves can be undone.</param>
    /// <param name="isCurrent">Whether the moves can be from the current month, false for an earlier or later
    /// one's.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<List<BudgetMove>> ToContractAsync(FinanceTrackerContext context, Guid userId,
        List<DomainBudgetMove> moves, List<VisibleItem<DomainBudget>> visible, BudgetMonth currentMonth,
        bool isCurrent, CancellationToken cancellationToken)
    {
        Dictionary<Guid, VisibleItem<DomainBudget>> byId = visible.ToDictionary(static x => x.Item.Id);
        List<Guid> others = moves.Select(static x => x.UserId).Where(x => x != userId).Distinct().ToList();
        Dictionary<Guid, string> names = [];

        if (others.Count > 0)
        {
            names = (await context.Users.AsNoTracking()
                    .Where(x => others.Contains(x.Id))
                    .ToListAsync(cancellationToken))
                .ToDictionary(static x => x.Id, PersonNames.Full);
        }

        return moves.Select(x => new BudgetMove
            {
                Id = x.Id,
                Month = x.MonthStart,
                FromBudgetId = x.FromBudgetId,
                FromBudgetName = NameOf(byId, x.FromBudgetId),
                ToBudgetId = x.ToBudgetId,
                ToBudgetName = NameOf(byId, x.ToBudgetId),
                Amount = x.Amount,
                Note = x.Note,
                MovedAt = DateTime.SpecifyKind(x.Created, DateTimeKind.Utc),
                MovedBy = x.UserId == userId ? null : names.GetValueOrDefault(x.UserId),
                CanUndo = CanUndo(x, byId, currentMonth, isCurrent)
            })
            .ToList();
    }

    /// <summary>
    /// What budget <paramref name="budgetId"/> is called, or <see cref="HiddenBudgetName"/> when the user can't see
    /// it.
    /// </summary>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="budgetId">The budget.</param>
    private static string NameOf(Dictionary<Guid, VisibleItem<DomainBudget>> visible, Guid budgetId)
    {
        if (visible.TryGetValue(budgetId, out VisibleItem<DomainBudget>? budget))
        {
            return budget.Item.Name;
        }

        return HiddenBudgetName;
    }

    /// <summary>
    /// Whether the user can undo <paramref name="move"/>. It's in the current month, and both its budgets are theirs to
    /// change.
    /// </summary>
    /// <param name="move">The move.</param>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="currentMonth">The current month.</param>
    /// <param name="isCurrent">Whether moves of the current month are being looked at at all.</param>
    internal static bool CanUndo(DomainBudgetMove move, Dictionary<Guid, VisibleItem<DomainBudget>> visible,
        BudgetMonth currentMonth, bool isCurrent)
    {
        if (!isCurrent || move.Month != currentMonth)
        {
            return false;
        }

        return CanChange(visible, move.FromBudgetId) && CanChange(visible, move.ToBudgetId);
    }

    /// <summary>
    /// Whether budget <paramref name="budgetId"/> is one the user sees and can change.
    /// </summary>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="budgetId">The budget.</param>
    private static bool CanChange(Dictionary<Guid, VisibleItem<DomainBudget>> visible, Guid budgetId) =>
        visible.TryGetValue(budgetId, out VisibleItem<DomainBudget>? budget) && budget.CanChange;

    /// <summary>
    /// Budget <paramref name="budgetId"/> from <paramref name="visible"/>, when the user can change it.
    /// </summary>
    /// <param name="visible">Every budget the user sees.</param>
    /// <param name="budgetId">The budget.</param>
    /// <exception cref="NotFoundException">They can't see it, or can't change it.</exception>
    internal static VisibleItem<DomainBudget> ChangeableIn(List<VisibleItem<DomainBudget>> visible, Guid budgetId)
    {
        VisibleItem<DomainBudget>? budget = visible.SingleOrDefault(x => x.Item.Id == budgetId);

        if (budget is null || !budget.CanChange)
        {
            throw new NotFoundException($"No budget {budgetId} the user can see or change was found.");
        }

        return budget;
    }
}
