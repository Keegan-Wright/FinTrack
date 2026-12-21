using System.ComponentModel;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.SavingsGoals;

/// <summary>
/// Tools for the user's savings goals.
/// </summary>
/// <param name="savingsGoalsService">Reads the goals, the same as the savings goals page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class SavingsGoalTools(ISavingsGoalsService savingsGoalsService, PageLinks pageLinks)
{
    /// <summary>
    /// How many months of a goal's history a result holds at most.
    /// </summary>
    public const int MostMonths = 24;

    /// <summary>
    /// Goes with a goal that has no history.
    /// </summary>
    private const string NoHistory =
        "That goal has no history, as goals the user types amounts in for keep none. Say that if it was asked about.";

    /// <summary>
    /// The user's savings goals, with the history of one of them when it's named.
    /// </summary>
    /// <param name="name">The goal to give the history of.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The goals, or a <see cref="ToolRefusal"/> for one the user doesn't have.</returns>
    [AiTool("get_savings_goals")]
    [Description("Lists the user's savings goals: what's saved, the target, and when each will be reached at " +
        "the current rate. Given a goal's name it also has what was saved at the end of each month.")]
    public async Task<object> GetSavingsGoalsAsync(
        [Description("A goal's name, for its history. Leave out for just the list.")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        List<SavingsGoal> goals = [];

        await foreach (SavingsGoal goal in savingsGoalsService.GetSavingsGoalsAsync(cancellationToken))
        {
            goals.Add(goal);
        }

        List<SavedInGoal>? history = null;

        if (!string.IsNullOrWhiteSpace(name))
        {
            if (NameMatch.Find(goals, name, static x => x.Name) is not { } named)
            {
                return NameMatch.Refuse("savings goal", name, goals.Select(static x => x.Name));
            }

            history = await HistoryAsync(named, cancellationToken);
        }

        return new SavingsGoalList(goals.ConvertAll(ToSummary), pageLinks.For(ToolLinks.SavingsGoals))
        {
            Note = NoteFor(goals, history),
            History = history is { Count: > 0 } ? history : null
        };
    }

    /// <summary>
    /// What to say about the goals, null for nothing.
    /// </summary>
    /// <param name="goals">The goals.</param>
    /// <param name="history">The history of the one named, null when none was.</param>
    private static string? NoteFor(List<SavingsGoal> goals, List<SavedInGoal>? history)
    {
        if (goals.Count == 0)
        {
            return ToolText.NoneKept("savings goals");
        }

        return history is { Count: 0 } ? NoHistory : null;
    }

    /// <summary>
    /// What a model sees of a goal.
    /// </summary>
    /// <param name="goal">The goal.</param>
    private static SavingsGoalSummary ToSummary(SavingsGoal goal)
    {
        DateOnly? targetDate = null;

        if (goal.TargetDate is { } target)
        {
            targetDate = DateOnly.FromDateTime(target);
        }

        return new SavingsGoalSummary(goal.Name, goal.Saved, goal.Target, targetDate, goal.MonthlyContribution,
            goal.ReachedBy, goal.NeededPerMonth, goal.OnTrack)
        {
            TrackedBy = goal.Source,
            Account = goal.AccountName,
            SharedBy = goal.SharedBy
        };
    }

    /// <summary>
    /// What a goal had saved at the end of each month, oldest first.
    /// </summary>
    /// <param name="goal">The goal.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<SavedInGoal>> HistoryAsync(SavingsGoal goal, CancellationToken cancellationToken)
    {
        List<BalancePoint> points =
            await savingsGoalsService.GetSavingsGoalHistoryAsync(goal.Id, cancellationToken);

        return points
            .OrderBy(static x => x.Date)
            .GroupBy(static x => (x.Date.Year, x.Date.Month))
            .Select(static x => x.Last())
            .TakeLast(MostMonths)
            .Select(static x => new SavedInGoal(x.Date, x.Amount, x.IsDerived))
            .ToList();
    }
}
