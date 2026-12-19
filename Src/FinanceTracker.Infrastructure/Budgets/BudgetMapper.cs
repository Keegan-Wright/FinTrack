using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.YearlyCosts;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using BudgetLimit = FinanceTracker.Contracts.Budgets.BudgetLimit;
using OneOffBudgetState = FinanceTracker.Contracts.Budgets.OneOffBudgetState;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;
using RolloverMode = FinanceTracker.Contracts.Budgets.RolloverMode;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// Between the domain's budgets and their contracts. The rollover modes share names, so they map by name.
/// </summary>
internal static class BudgetMapper
{
    /// <param name="budget">The budget.</param>
    /// <param name="currentMonth">The month whose limit is shown as the budget's monthly limit.</param>
    /// <param name="sharing">How it's shared with the user, none for their own unshared one.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    public static Budget ToContract(DomainBudget budget, BudgetMonth currentMonth, BudgetSharing? sharing = null,
        bool isInView = true) =>
        new()
        {
            Id = budget.Id,
            Name = budget.Name,
            TagIds = budget.TagIds.ToList(),
            RolloverMode = Enum.Parse<RolloverMode>(budget.RolloverMode.ToString()),
            MonthlyLimit = MonthlyLimitOf(budget, currentMonth),
            Limits = budget.Limits.Select(static x => new BudgetLimit { From = x.From, Amount = x.Amount }).ToList(),
            OneOff = ToContract(budget.OneOff),
            SavingsGoalId = sharing?.SharedBy is null ? budget.SavingsGoalId : null,
            SharedBy = sharing?.SharedBy,
            CanChange = sharing?.CanChange ?? true,
            IsHousehold = sharing?.IsHousehold ?? false,
            TagNames = sharing?.TagNames ?? [],
            TagChoices = sharing?.TagChoices ?? [],
            AccountIds = budget.AccountIds.ToList(),
            CountsTransfersOut = budget.CountsTransfersOut,
            AccountNames = sharing?.AccountNames ?? [],
            AccountChoices = sharing?.AccountChoices ?? [],
            BelongsToHouseholdMemberId = budget.BelongsToHouseholdMemberId,
            IsInView = isInView
        };

    /// <summary>
    /// A monthly budget's limit for <paramref name="currentMonth"/>, or its first one's when it starts later. Nothing
    /// for a one-off budget, which has a total instead.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="currentMonth">The current month.</param>
    private static decimal MonthlyLimitOf(DomainBudget budget, BudgetMonth currentMonth)
    {
        if (budget.IsOneOff)
        {
            return 0;
        }

        return budget.LimitFor(currentMonth) ?? budget.Limits[^1].Amount;
    }

    public static BudgetStatus ToContract(DomainBudget budget, BudgetMonthResult result,
        BudgetSharing? sharing = null) => new()
    {
        SharedBy = sharing?.SharedBy,
        IsHousehold = sharing?.IsHousehold ?? false,
        CanChange = sharing?.CanChange ?? true,
        BudgetId = budget.Id,
        Name = budget.Name,
        CoversNothing = budget.CoversNothing,
        Limit = result.Limit,
        CarriedIn = result.CarriedIn,
        Moved = result.Moved,
        Available = result.Available,
        Spent = result.Spent,
        Pending = result.Pending,
        Remaining = result.Remaining,
        ExpectedByNow = result.ExpectedByNow,
        OnPace = result.OnPace,
        OnPaceFor = result.OnPaceFor,
        GoingOver = result.GoingOver
    };

    /// <summary>
    /// A one-off budget's days and total, null for a monthly one. The day it counts from is only given when it's
    /// earlier than its first.
    /// </summary>
    /// <param name="oneOff">The days and total.</param>
    private static OneOffBudget? ToContract(OneOffBudgetDetails? oneOff)
    {
        if (oneOff is null)
        {
            return null;
        }

        return new OneOffBudget
        {
            StartsOn = oneOff.StartsOn,
            EndsOn = oneOff.EndsOn,
            CountsFrom = oneOff.CountsFrom < oneOff.StartsOn ? oneOff.CountsFrom : null,
            Total = oneOff.Total,
            KeepsOutOfMonthly = oneOff.KeepsOutOfMonthly
        };
    }

    /// <param name="budget">A one-off budget.</param>
    /// <param name="result">How it's doing.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="sharing">How it's shared with the user.</param>
    /// <param name="goal">The goal the user saves up for it in, null for none.</param>
    public static OneOffBudgetStatus ToContract(DomainBudget budget, OneOffBudgetResult result, DateOnly today,
        BudgetSharing sharing, SavingsGoal? goal) => new()
    {
        BudgetId = budget.Id,
        Name = budget.Name,
        CoversNothing = budget.CoversNothing,
        State = StateOn(budget.OneOff!, today),
        StartsOn = budget.OneOff!.StartsOn,
        EndsOn = budget.OneOff.EndsOn,
        CountsFrom = budget.OneOff.CountsFrom,
        Total = result.Total,
        Spent = result.Spent,
        PaidBefore = result.PaidBefore,
        Pending = result.Pending,
        Remaining = result.Remaining,
        ExpectedByNow = result.ExpectedByNow,
        OnPace = result.OnPace,
        OnPaceFor = result.OnPaceFor,
        GoingOver = result.GoingOver,
        SavingsGoalId = goal?.Id,
        SavingsGoalName = goal?.Name,
        Saved = goal?.Saved ?? 0,
        SetAsidePerMonth = SetAside(budget.OneOff, result, today, goal),
        SharedBy = sharing.SharedBy,
        IsHousehold = sharing.IsHousehold,
        CanChange = sharing.CanChange
    };

    /// <summary>
    /// What to save a month to have what's left of a one-off budget by its first day. What's already paid ahead doesn't
    /// need saving for. Nothing once it's started or without a goal.
    /// </summary>
    /// <param name="oneOff">Its days.</param>
    /// <param name="result">How it's doing.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="goal">The goal it's saved up for in, null for none.</param>
    private static decimal SetAside(OneOffBudgetDetails oneOff, OneOffBudgetResult result, DateOnly today,
        SavingsGoal? goal)
    {
        if (goal is null || today >= oneOff.StartsOn)
        {
            return 0;
        }

        return YearlyCostCalculator.SetAside(result.Remaining, goal.Saved, today, oneOff.StartsOn);
    }

    /// <summary>
    /// Where <paramref name="oneOff"/> is in its days on <paramref name="today"/>. It's still running on its last.
    /// </summary>
    /// <param name="oneOff">The days.</param>
    /// <param name="today">Today where the user is.</param>
    public static OneOffBudgetState StateOn(OneOffBudgetDetails oneOff, DateOnly today)
    {
        if (today < oneOff.StartsOn)
        {
            return OneOffBudgetState.Upcoming;
        }

        return today > oneOff.EndsOn ? OneOffBudgetState.Ended : OneOffBudgetState.Running;
    }

    /// <param name="oneOff">The days and total asked for.</param>
    public static OneOffBudgetDetails ToDomain(OneOffBudget oneOff) =>
        new(oneOff.StartsOn, oneOff.EndsOn, oneOff.CountsFrom ?? oneOff.StartsOn, oneOff.Total,
            oneOff.KeepsOutOfMonthly);

    public static DomainRolloverMode ToDomain(RolloverMode rolloverMode) =>
        Enum.Parse<DomainRolloverMode>(rolloverMode.ToString());
}
