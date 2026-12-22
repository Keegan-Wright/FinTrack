using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.YearlyCosts;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using ContractSavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// The savings goals one-off budgets are saved up for in.
/// </summary>
internal static class OneOffBudgetGoals
{
    /// <summary>
    /// Saves up for a one-off budget in the goal asked for, a new one named after it, or none. Nothing to do for a
    /// monthly one.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user, the budget's owner.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="budget">The user's own budget, its days and total already as asked for.</param>
    /// <param name="save">What was asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">The goal already saves for another one-off budget still to start.
    /// </exception>
    internal static async Task SaveUpForAsync(FinanceTrackerContext context, Guid userId, DateOnly today,
        DomainBudget budget, SaveBudget save, CancellationToken cancellationToken)
    {
        if (!budget.IsOneOff)
        {
            return;
        }

        if (save.CreateSavingsGoal)
        {
            await SavingsGoalNames.EnsureFreeAsync(context, userId, budget.Name, null, cancellationToken);
            DomainSavingsGoal created = NewGoalFor(userId, budget, budget.OneOff, today);
            context.SavingsGoals.Add(created);
            budget.LinkSavingsGoal(created, today);

            return;
        }

        if (save.SavingsGoalId is not { } goalId)
        {
            budget.UnlinkSavingsGoal();

            return;
        }

        DomainSavingsGoal goal = await context.SavingsGoals.OwnedBy(userId)
            .SingleOrNotFoundAsync(x => x.Id == goalId, "savings goal", cancellationToken);

        // What's saved can only go towards one at a time, a goal is free again once its trip has started
        List<DomainBudget> savedForInIt = await context.Budgets.OwnedBy(userId).AsNoTracking()
            .Where(x => x.SavingsGoalId == goalId && x.Id != budget.Id)
            .ToListAsync(cancellationToken);

        if (today < budget.OneOff.StartsOn && savedForInIt.Exists(x => today < x.OneOff!.StartsOn))
        {
            throw new DomainRuleException("This goal already saves for another one-off budget.");
        }

        budget.LinkSavingsGoal(goal, today);
    }

    /// <summary>
    /// The goal made to save up for <paramref name="budget"/>, named after it. What to put in it a month is its total
    /// over the months until it starts.
    /// </summary>
    /// <param name="userId">The user, the goal's owner.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="oneOff">Its days and total.</param>
    /// <param name="today">Today where the user is.</param>
    private static DomainSavingsGoal NewGoalFor(Guid userId, DomainBudget budget, OneOffBudgetDetails oneOff,
        DateOnly today)
    {
        decimal monthly = 0;

        if (today < oneOff.StartsOn)
        {
            monthly = YearlyCostCalculator.SetAside(oneOff.Total, 0, today, oneOff.StartsOn);
        }

        return new DomainSavingsGoal(userId, budget.Name, 0, monthly, oneOff.Total, null);
    }

    /// <summary>
    /// Keeps the owner's goal aimed at a one-off budget's total and first day once someone it's shared with changes
    /// them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The budget, already changed.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task AimGoalAsync(FinanceTrackerContext context, DomainBudget budget, DateOnly today,
        CancellationToken cancellationToken)
    {
        if (budget.SavingsGoalId is not { } goalId)
        {
            return;
        }

        DomainSavingsGoal goal = await context.SavingsGoals.OwnedBy(budget.UserId)
            .SingleAsync(x => x.Id == goalId, cancellationToken);

        budget.LinkSavingsGoal(goal, today);
    }

    /// <summary>
    /// Saves, keeping the names of savings goals apart when one was made for the budget.
    /// </summary>
    /// <param name="context">The context to save.</param>
    /// <param name="save">What was asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">A goal already has the budget's name.</exception>
    internal static async Task SaveAsync(FinanceTrackerContext context, SaveBudget save,
        CancellationToken cancellationToken)
    {
        if (save.CreateSavingsGoal)
        {
            await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, save.Name,
                cancellationToken);

            return;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The user's savings goals by id, none read when none of <paramref name="oneOffs"/> has one to show.
    /// </summary>
    /// <param name="savingsGoalsService">Gives the user's savings goals.</param>
    /// <param name="oneOffs">The one-off budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<Dictionary<Guid, ContractSavingsGoal>> GoalsForAsync(
        ISavingsGoalsService savingsGoalsService, List<VisibleItem<DomainBudget>> oneOffs,
        CancellationToken cancellationToken)
    {
        if (!oneOffs.Exists(static x => x.IsOwn && x.Item.SavingsGoalId is not null))
        {
            return [];
        }

        return await savingsGoalsService.GetSavingsGoalsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// The goal the user saves up for <paramref name="oneOff"/> in, null without one or when it's someone else's.
    /// </summary>
    /// <param name="oneOff">The one-off budget.</param>
    /// <param name="goals">The user's goals, by id.</param>
    internal static ContractSavingsGoal? GoalOf(VisibleItem<DomainBudget> oneOff,
        Dictionary<Guid, ContractSavingsGoal> goals)
    {
        if (!oneOff.IsOwn || oneOff.Item.SavingsGoalId is not { } goalId)
        {
            return null;
        }

        return goals.GetValueOrDefault(goalId);
    }
}
