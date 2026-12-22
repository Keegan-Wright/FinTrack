using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Domain.PaydayAllocations;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// A starting payday allocation for someone who hasn't set one up, from their own budgets, goals, debts and bills.
/// Bills come first, then budgets, debts and goals, with what's left staying in the account.
/// </summary>
internal static class PaydayAllocationSuggestion
{
    /// <summary>
    /// The suggested lines, each new so the allocation gives it an id.
    /// </summary>
    /// <param name="accountId">The account the money arrives in, null when it isn't known yet.</param>
    /// <param name="budgets">The budgets the user sees.</param>
    /// <param name="goals">The savings goals the user sees.</param>
    /// <param name="oneOffs">The one-off budgets the user sees, for the goals they're saved up for in.</param>
    /// <param name="debts">The debts the user sees.</param>
    /// <param name="hasBills">Whether the user has any bills.</param>
    /// <param name="inView">Whether an account is one the user sees, to move money to.</param>
    public static List<AllocationLine> Lines(Guid? accountId, IEnumerable<Budget> budgets,
        IEnumerable<SavingsGoal> goals, IEnumerable<OneOffBudgetStatus> oneOffs, IEnumerable<Debt> debts,
        bool hasBills, Func<Guid, bool> inView)
    {
        ArgumentNullException.ThrowIfNull(budgets);
        ArgumentNullException.ThrowIfNull(goals);
        ArgumentNullException.ThrowIfNull(oneOffs);
        ArgumentNullException.ThrowIfNull(debts);
        ArgumentNullException.ThrowIfNull(inView);

        List<AllocationLine> lines = [];

        if (hasBills)
        {
            lines.Add(Line(AllocationLineKind.Bills, targetId: null, accountTo: null));
        }

        // Household budgets need the user's share, which only they know, so they're left for them to add
        IEnumerable<Budget> ownBudgets = budgets
            .Where(static x => x.SharedBy is null && !x.IsHousehold)
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase);

        foreach (Budget budget in ownBudgets)
        {
            lines.Add(Line(AllocationLineKind.Budget, budget.Id, MovedTo(OnlyAccount(budget), accountId, inView)));
        }

        IEnumerable<Debt> debtsBeingPaid = debts
            .Where(static x => x.SharedBy is null && x.MonthlyPayment > 0 && x.Owed > 0)
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase);

        foreach (Debt debt in debtsBeingPaid)
        {
            lines.Add(Line(AllocationLineKind.Debt, debt.Id, MovedTo(debt.AccountId, accountId, inView)));
        }

        // A goal saving for a trip still to start needs money in it, whatever its own monthly amount
        HashSet<Guid> savedForOneOffs =
        [
            .. oneOffs.Where(static x => x.SetAsidePerMonth > 0).Select(static x => x.SavingsGoalId).OfType<Guid>()
        ];

        IEnumerable<SavingsGoal> goalsBeingSaved = goals
            .Where(static x => x.SharedBy is null && !IsReached(x))
            .Where(x => x.MonthlyContribution > 0 || savedForOneOffs.Contains(x.Id))
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase);

        foreach (SavingsGoal goal in goalsBeingSaved)
        {
            lines.Add(Line(AllocationLineKind.SavingsGoal, goal.Id, MovedTo(goal.AccountId, accountId, inView)));
        }

        lines.Add(Line(AllocationLineKind.Remainder, targetId: null, accountTo: null));

        return lines;
    }

    /// <summary>
    /// The one account a budget covers, null when it covers none or several.
    /// </summary>
    /// <param name="budget">The budget.</param>
    public static Guid? OnlyAccount(Budget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);

        if (budget.AccountIds.Count != 1)
        {
            return null;
        }

        return budget.AccountIds[0];
    }

    /// <summary>
    /// Whether a goal has its target saved.
    /// </summary>
    /// <param name="goal">The goal.</param>
    public static bool IsReached(SavingsGoal goal)
    {
        ArgumentNullException.ThrowIfNull(goal);

        return goal.Target > 0 && goal.Saved >= goal.Target;
    }

    /// <summary>
    /// The account a line's money is moved to, null when it stays in the account it arrived in.
    /// </summary>
    /// <param name="targetAccountId">The account its budget, goal or debt is on, if any.</param>
    /// <param name="accountId">The account the money arrives in, null when not known yet.</param>
    /// <param name="inView">Whether an account is one the user sees.</param>
    private static Guid? MovedTo(Guid? targetAccountId, Guid? accountId, Func<Guid, bool> inView)
    {
        if (targetAccountId is not { } target || target == accountId || !inView(target))
        {
            return null;
        }

        return target;
    }

    /// <summary>
    /// A new line asking for what its kind suggests.
    /// </summary>
    /// <param name="kind">What it's for.</param>
    /// <param name="targetId">Its budget, goal or debt.</param>
    /// <param name="accountTo">The account it moves money to, null for it to stay.</param>
    private static AllocationLine Line(AllocationLineKind kind, Guid? targetId, Guid? accountTo)
    {
        AllocationDestination destination = AllocationDestination.StaysInAccount;

        if (accountTo is not null)
        {
            destination = AllocationDestination.Account;
        }

        return new AllocationLine(Guid.Empty, kind, targetId, Name: null, destination, accountTo,
            AllocationAmount.Suggested, Value: null, FullLimit: false);
    }
}
